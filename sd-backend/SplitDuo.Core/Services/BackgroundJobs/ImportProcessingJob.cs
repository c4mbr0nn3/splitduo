using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Quartz;
using SplitDuo.Core.Caching;
using SplitDuo.Core.Domain;
using SplitDuo.Core.Domain.Entities;
using SplitDuo.Core.Domain.Enums;
using SplitDuo.Core.Factories;
using SplitDuo.Core.Persistence;

namespace SplitDuo.Core.Services.BackgroundJobs;

[DisallowConcurrentExecution]
public class ImportProcessingJob(
    ILogger<ImportProcessingJob> logger,
    IUnitOfWork unitOfWork,
    IImportServiceFactory importServiceFactory,
    TimeProvider timeProvider,
    ICacheInvalidator cacheInvalidator) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        var importGuid = context.JobDetail.JobDataMap.GetString("ImportGuid");
        var importTypeString = context.JobDetail.JobDataMap.GetString("ImportType");

        // Validate required job data first
        if (string.IsNullOrEmpty(importGuid))
        {
            logger.LogError("ImportProcessingJob: Missing ImportGuid in job data");
            return;
        }

        if (!Guid.TryParse(importGuid, out var guid))
        {
            logger.LogError("ImportProcessingJob: Invalid ImportGuid format: {ImportGuid}", importGuid);
            return;
        }

        logger.LogInformation("Starting import processing for Import: {ImportGuid}", importGuid);

        var import = await unitOfWork.Imports
            .FirstOrDefaultAsync(i => i.Guid == guid);

        if (import == null)
        {
            logger.LogError("Import not found: {ImportGuid}", importGuid);
            return;
        }

        // Load the group separately: the required-navigation include would hide an import whose
        // group was deleted, and the job would silently no-op instead of failing the import.
        var group = await unitOfWork.Groups.FirstOrDefaultAsync(g => g.Id == import.GroupId);
        if (group == null || !group.IsWritable())
        {
            await HandleImportFailure(import, "Group is archived or deleted");
            return;
        }

        if (import.TempFile == null || import.TempFile.Length == 0)
        {
            await HandleImportFailure(import, "Temporary file is missing or empty");
            return;
        }

        if (string.IsNullOrEmpty(importTypeString))
        {
            await HandleImportFailure(import, "Missing ImportType in job data");
            return;
        }

        if (!Enum.TryParse<ImportType>(importTypeString, out var importType))
        {
            await HandleImportFailure(import, $"Invalid ImportType: {importTypeString}");
            return;
        }

        await ProcessImportAsync(import, importType, group);
    }

    private async Task HandleImportFailure(Import import, string errorMessage)
    {
        var importGuid = import.Guid.ToString();
        logger.LogError("ImportProcessingJob: {ErrorMessage} for Import: {ImportGuid}", errorMessage, importGuid);

        try
        {
            var currentTime = timeProvider.GetUtcNow();
            import.Status = ImportStatus.Failed;
            import.TempFile = null;
            import.CompletedAt = currentTime.ToUnixTimeSeconds();
            import.Duration = import.StartedAt.HasValue
                ? (currentTime.ToUnixTimeSeconds() - import.StartedAt.Value) * 1000
                : 0;
            import.ErrorDetails = errorMessage;

            await unitOfWork.SaveChangesAsync();
            logger.LogInformation("Updated import status to Failed for Import: {ImportGuid}", importGuid);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to update import status for Import: {ImportGuid}", importGuid);
        }
    }

    private async Task ProcessImportAsync(Import import, ImportType importType, Group group)
    {
        var startTime = timeProvider.GetUtcNow();
        import.StartedAt = startTime.ToUnixTimeSeconds();
        import.Status = ImportStatus.Processing;

        try
        {
            await unitOfWork.SaveChangesAsync();

            // Get the appropriate import service using the factory
            var importService = importServiceFactory.GetImportService(importType);

            // Process import using the service - this now handles transactions internally
            // TempFile null/empty is checked at the start of Execute(); capture to local so the
            // compiler keeps the non-null guarantee across the SaveChangesAsync above.
            var file = import.TempFile!;
            var result = await importService.ProcessImportAsync(file, import.GroupId, import.Id);

            var completedTime = timeProvider.GetUtcNow();
            import.CompletedAt = completedTime.ToUnixTimeSeconds();
            import.Duration = (completedTime - startTime).Milliseconds;

            if (result.IsSuccess)
            {
                import.Status = ImportStatus.Completed;
                import.TempFile = null;
                import.RecordsCount = result.Value;
                logger.LogInformation(
                    "Import completed successfully: {ImportGuid}, Records: {RecordsCount}",
                    import.Guid,
                    result.Value);

                // Invalidate cache for the group whose expenses changed
                await cacheInvalidator.InvalidateGroupAsync(group.Guid.ToString());
            }
            else
            {
                import.Status = ImportStatus.Failed;
                import.TempFile = null;
                import.ErrorDetails = result.Error;
                logger.LogError("Import failed: {ImportGuid}, Error: {Error}", import.Guid, result.Error);
            }
        }
        catch (Exception ex)
        {
            var completedTime = timeProvider.GetUtcNow();
            import.CompletedAt = completedTime.ToUnixTimeSeconds();
            import.Duration = (completedTime - startTime).Milliseconds;
            import.Status = ImportStatus.Failed;
            import.TempFile = null;
            import.ErrorDetails = "Import processing failed";

            logger.LogError(ex, "Import processing failed: {ImportGuid}", import.Guid);
        }
        finally
        {
            await unitOfWork.SaveChangesAsync();
        }
    }
}