using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SplitDuo.Core.Domain.Entities;
using SplitDuo.Core.Domain.Enums;
using SplitDuo.Core.Options;
using SplitDuo.Core.Persistence;

namespace SplitDuo.Core.Services;

public class DataSeederService(
    IServiceProvider serviceProvider,
    ILogger<DataSeederService> logger,
    TimeProvider timeProvider,
    IHostEnvironment hostEnvironment)
    : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var appOptions = scope.ServiceProvider.GetRequiredService<IOptions<AppOptions>>();

        await SeedInitialUserAsync(context, appOptions);
        await SeedDemoDataAsync(context, appOptions);
        await SeedDemoAiCallLogsAsync(context, appOptions);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task SeedInitialUserAsync(AppDbContext context, IOptions<AppOptions> appOptions)
    {
        if (await context.Users.AnyAsync())
        {
            logger.LogInformation("Users already exist, skipping initial user creation");
            return;
        }

        var credentialPolicy = BootstrapCredentialPolicy.Evaluate(
            appOptions.Value.InitialUserPassword, hostEnvironment.IsProduction());
        if (!credentialPolicy.IsAccepted)
        {
            throw new InvalidOperationException(credentialPolicy.ErrorMessage);
        }

        using var scope = serviceProvider.CreateScope();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        var firstUser = new User
        {
            Email = appOptions.Value.InitialUserEmail,
            FirstName = appOptions.Value.InitialUserFirstName,
            LastName = appOptions.Value.InitialUserLastName,
            PasswordHash = passwordHasher.HashPassword(null!, appOptions.Value.InitialUserPassword),
            GlobalRole = GlobalRole.SystemAdmin
        };

        context.Users.Add(firstUser);
        await context.SaveChangesAsync();

        logger.LogInformation("Initial system admin user created: {Email}", firstUser.Email);
    }

    private async Task SeedDemoAiCallLogsAsync(AppDbContext context, IOptions<AppOptions> appOptions)
    {
        if (!appOptions.Value.SeedDemoData) return;
        if (await context.AiCallLogs.AnyAsync())
        {
            logger.LogInformation("AI call logs already exist, skipping demo AI usage seeding");
            return;
        }

        var demoUsers = await context.Users
            .Where(u => u.Email == "alice@splitduo.demo" || u.Email == "bob@splitduo.demo" ||
                        u.Email == "clara@splitduo.demo" || u.Email == "sam@splitduo.demo" ||
                        u.Email == "jamie@splitduo.demo" || u.Email == "tom@splitduo.demo")
            .Select(u => u.Id)
            .ToListAsync();

        if (demoUsers.Count == 0)
        {
            logger.LogWarning("Demo users not found, skipping demo AI usage seeding");
            return;
        }

        var now = timeProvider.GetUtcNow();
        var random = new Random(20260927); // fixed seed — demo data is reproducible across runs

        var features = new[] { "receipt_parse" };
        var models = new[] { "gemma-3-27b-it", "qwen2.5-vl-72b-instruct" };
        // (weight, minMs, maxMs) — most calls fast, a tail of slow ones for the latency average
        var latencyBands = new[] { (70, 450, 2200), (22, 2200, 9000), (8, 9000, 30000) };

        var logs = new List<AiCallLog>();

        for (var dayOffset = 29; dayOffset >= 0; dayOffset--)
        {
            // Roughly 6–20 calls per day, tapering off for the older half of the window.
            var callCount = random.Next(6, 21) - (dayOffset > 14 ? random.Next(2, 7) : 0);
            callCount = Math.Max(1, callCount);

            for (var i = 0; i < callCount; i++)
            {
                var requestedAtUtc = now
                    .AddDays(-dayOffset)
                    .AddHours(-random.Next(0, 24))
                    .AddMinutes(-random.Next(0, 60))
                    .AddSeconds(-random.Next(0, 60));

                var requestedAt = requestedAtUtc.ToUnixTimeSeconds();
                var success = random.NextDouble() > 0.12; // ~12% end-to-end failures
                var latencyMs = PickLatency(random, latencyBands);
                var inputTokens = random.Next(700, 2600);
                var outputTokens = random.Next(40, 420);

                logs.Add(new AiCallLog
                {
                    UserId = demoUsers[random.Next(demoUsers.Count)],
                    Feature = features[random.Next(features.Length)],
                    Model = models[random.Next(models.Length)],
                    RequestedAt = requestedAt,
                    RespondedAt = requestedAt + Math.Max(1, latencyMs / 1000),
                    LatencyMs = latencyMs,
                    // Failed calls record no tokens (mirrors the runtime behaviour in ReceiptParserService).
                    InputTokens = success ? inputTokens : null,
                    OutputTokens = success ? outputTokens : null,
                    TotalTokens = success ? inputTokens + outputTokens : null,
                    Success = success,
                    ErrorMessage = success ? null : PickErrorMessage(random)
                });
            }
        }

        context.AiCallLogs.AddRange(logs);
        await context.SaveChangesAsync();

        logger.LogInformation("Demo AI usage seeded: {Count} ai_call_logs rows", logs.Count);
    }

    private static int PickLatency(Random random, (int Weight, int MinMs, int MaxMs)[] bands)
    {
        var totalWeight = bands.Sum(b => b.Weight);
        var roll = random.Next(0, totalWeight);
        foreach (var (weight, minMs, maxMs) in bands)
        {
            if (roll < weight) return random.Next(minMs, maxMs);
            roll -= weight;
        }

        return random.Next(bands[0].MinMs, bands[0].MaxMs);
    }

    private static string PickErrorMessage(Random random)
    {
        var messages = new[]
        {
            "Failed to parse receipt JSON",
            "The operation was canceled.",
            "Connection refused (the model server was probably restarting)",
            "Response exceeded the maximum output token count"
        };
        return messages[random.Next(messages.Length)];
    }

    private async Task SeedDemoDataAsync(AppDbContext context, IOptions<AppOptions> appOptions)
    {
        if (!appOptions.Value.SeedDemoData) return;
        if (await context.Users.AnyAsync(u => u.Email == "alice@splitduo.demo")) return;

        using var scope = serviceProvider.CreateScope();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var demoHash = passwordHasher.HashPassword(null!, "demo1234");

        var alice = new UserBuilder().Email("alice@splitduo.demo").Name("Alice", "Martin").Hash(demoHash).Build();
        var bob = new UserBuilder().Email("bob@splitduo.demo").Name("Bob", "Martin").Hash(demoHash).Build();
        var clara = new UserBuilder().Email("clara@splitduo.demo").Name("Clara", "Dubois").Hash(demoHash).Build();
        var sam = new UserBuilder().Email("sam@splitduo.demo").Name("Sam", "Rivera").Hash(demoHash).Build();
        var jamie = new UserBuilder().Email("jamie@splitduo.demo").Name("Jamie", "Ngo").Hash(demoHash).Build();
        var tom = new UserBuilder().Email("tom@splitduo.demo").Name("Tom", "Reyes").Hash(demoHash).Build();
        context.Users.AddRange(alice, bob, clara, sam, jamie, tom);
        await context.SaveChangesAsync();

        // ── Group 1: Our Expenses (Alice + Bob) ──────────────────────────────
        var group1 = new GroupBuilder().Name("Our Expenses").CreatedBy(alice.Id).Build();
        context.Groups.Add(group1);
        await context.SaveChangesAsync();

        context.GroupMembers.AddRange(
            new GroupMemberBuilder().Group(group1.Id).User(alice.Id).Role(GroupRole.Admin).Slot(1).Build(),
            new GroupMemberBuilder().Group(group1.Id).User(bob.Id).Role(GroupRole.Member).Slot(2).Build()
        );
        await context.SaveChangesAsync();

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().DateTime);

        var group1Expenses =
            new (string Title, decimal Amount, bool PaidByAlice, ExpenseCategory Category, PaymentMode PaymentMode)[]
            {
                ("Rent (the real villain)", 750.00m, true, ExpenseCategory.Housing, PaymentMode.Transfer),
                ("Suspiciously large cheese haul", 38.60m, true, ExpenseCategory.Groceries, PaymentMode.Card),
                ("Gym membership (aspirational)", 40.00m, false, ExpenseCategory.Health, PaymentMode.Card),
                ("IKEA: 3 hours, 1 shelf, 1 argument", 49.90m, false, ExpenseCategory.Shopping, PaymentMode.Card),
                ("Plants that will definitely survive", 27.50m, true, ExpenseCategory.Shopping, PaymentMode.Card),
                ("Electricity bill", 64.00m, false, ExpenseCategory.Utilities, PaymentMode.Transfer),
                ("Late night kebab after the movie", 23.80m, false, ExpenseCategory.Dining, PaymentMode.Cash),
                ("Wine for \"cooking\"", 18.40m, true, ExpenseCategory.Groceries, PaymentMode.Card),
                ("Netflix (we watch 1 show per year)", 13.99m, false, ExpenseCategory.Entertainment,
                    PaymentMode.OnlineService),
                ("Spontaneous sushi date", 74.00m, true, ExpenseCategory.Dining, PaymentMode.Card),
                ("Doctor visit (WebMD said it was fine)", 30.00m, true, ExpenseCategory.Health, PaymentMode.Cash),
                ("Spotify Family", 15.99m, true, ExpenseCategory.Entertainment, PaymentMode.OnlineService),
                ("Metro monthly pass", 38.00m, false, ExpenseCategory.Transportation, PaymentMode.Card),
                ("Couples pottery class (R.I.P. the vase)", 55.00m, true, ExpenseCategory.Entertainment,
                    PaymentMode.Card),
                ("Impulse buy: bread maker", 89.00m, false, ExpenseCategory.Shopping, PaymentMode.OnlineService),
                ("Fancy olive oil we'll never finish", 14.90m, true, ExpenseCategory.Groceries, PaymentMode.Card),
                ("Parking fine (Bob's fault, allegedly)", 40.00m, false, ExpenseCategory.Transportation,
                    PaymentMode.Cash),
                ("Internet bill", 29.99m, false, ExpenseCategory.Utilities, PaymentMode.Transfer),
                ("Weekend trip to the coast", 210.00m, true, ExpenseCategory.Travel, PaymentMode.Card),
                ("Third pizza this week (no regrets)", 26.00m, false, ExpenseCategory.Dining, PaymentMode.Card),
            };

        for (var i = 0; i < group1Expenses.Length; i++)
        {
            var (title, amount, paidByAlice, category, paymentMode) = group1Expenses[i];
            var expense = new ExpenseBuilder()
                .InGroup(group1.Id).Title(title).Amount(amount)
                .PaidBy(paidByAlice ? alice.Id : bob.Id)
                .Date(today.AddDays(-(7 + i * 6)))
                .Category(category).PaymentMode(paymentMode)
                .Build();
            await AddExpenseWithSplitsAsync(context, expense, [
                (alice.Id, amount / 2),
                (bob.Id, amount / 2),
            ]);
        }

        // ── Group 2: The Flat (Alice + Clara + Sam) ──────────────────────────
        var group2 = new GroupBuilder().Name("The Flat").CreatedBy(alice.Id).Build();
        context.Groups.Add(group2);
        await context.SaveChangesAsync();

        context.GroupMembers.AddRange(
            new GroupMemberBuilder().Group(group2.Id).User(alice.Id).Role(GroupRole.Admin).Slot(1).Build(),
            new GroupMemberBuilder().Group(group2.Id).User(clara.Id).Role(GroupRole.Member).Slot(2).Build(),
            new GroupMemberBuilder().Group(group2.Id).User(sam.Id).Role(GroupRole.Member).Slot(3).Build()
        );
        await context.SaveChangesAsync();

        // Newest ~8 days ago, spread ~5 days apart (oldest ~7 weeks ago)
        var group2Expenses =
            new (string Title, decimal Amount, int PaidById, ExpenseCategory Category, PaymentMode PaymentMode)[]
            {
                ("Rent — this month", 900.00m, sam.Id, ExpenseCategory.Housing, PaymentMode.Transfer),
                ("Electricity bill", 72.30m, clara.Id, ExpenseCategory.Utilities, PaymentMode.Transfer),
                ("Internet", 34.99m, sam.Id, ExpenseCategory.Utilities, PaymentMode.Transfer),
                ("Groceries run", 81.50m, clara.Id, ExpenseCategory.Groceries, PaymentMode.Card),
                ("Cleaning supplies", 22.40m, alice.Id, ExpenseCategory.Shopping, PaymentMode.Card),
                ("New vacuum (it was necessary)", 119.00m, sam.Id, ExpenseCategory.Shopping, PaymentMode.OnlineService),
                ("Thai takeaway Friday", 47.70m, alice.Id, ExpenseCategory.Dining, PaymentMode.Cash),
                ("Coffee machine filter packs", 18.90m, clara.Id, ExpenseCategory.Groceries, PaymentMode.Card),
                ("Shared Netflix", 17.99m, sam.Id, ExpenseCategory.Entertainment, PaymentMode.OnlineService),
            };

        for (var i = 0; i < group2Expenses.Length; i++)
        {
            var (title, amount, paidById, category, paymentMode) = group2Expenses[i];
            var expense = new ExpenseBuilder()
                .InGroup(group2.Id).Title(title).Amount(amount).PaidBy(paidById)
                .Date(today.AddDays(-(8 + i * 5)))
                .Category(category).PaymentMode(paymentMode)
                .Build();
            var share3 = Math.Round(amount / 3, 2, MidpointRounding.AwayFromZero);
            var remainder3 = amount - share3 * 3; // add remainder to first member to satisfy sum-to-total
            await AddExpenseWithSplitsAsync(context, expense, [
                (alice.Id, share3 + remainder3),
                (clara.Id, share3),
                (sam.Id, share3),
            ]);
        }

        // ── Group 3: Lisbon Weekend (Alice + Bob + Clara + Jamie) ─────────────
        var group3 = new GroupBuilder().Name("Lisbon Weekend").CreatedBy(alice.Id).Build();
        context.Groups.Add(group3);
        await context.SaveChangesAsync();

        context.GroupMembers.AddRange(
            new GroupMemberBuilder().Group(group3.Id).User(alice.Id).Role(GroupRole.Admin).Slot(1).Build(),
            new GroupMemberBuilder().Group(group3.Id).User(bob.Id).Role(GroupRole.Member).Slot(2).Build(),
            new GroupMemberBuilder().Group(group3.Id).User(clara.Id).Role(GroupRole.Member).Slot(3).Build(),
            new GroupMemberBuilder().Group(group3.Id).User(jamie.Id).Role(GroupRole.Member).Slot(4).Build()
        );
        await context.SaveChangesAsync();

        // Trip was ~6 weeks ago, all expenses within a 4-day window
        var tripStart = today.AddDays(-42);
        var group3Expenses =
            new (string Title, decimal Amount, int PaidById, ExpenseCategory Category, PaymentMode PaymentMode, int
                DayOffset)[]
                {
                    ("Airbnb (3 nights)", 480.00m, bob.Id, ExpenseCategory.Travel, PaymentMode.OnlineService, 0),
                    ("Flights (group booking)", 620.00m, bob.Id, ExpenseCategory.Travel, PaymentMode.Card, 0),
                    ("Dinner at Tasca do Chico", 112.00m, clara.Id, ExpenseCategory.Dining, PaymentMode.Card, 1),
                    ("Pastéis de Belém (40 pastries)", 24.00m, jamie.Id, ExpenseCategory.Dining, PaymentMode.Cash, 1),
                    ("Hop-on hop-off bus", 68.00m, alice.Id, ExpenseCategory.Transportation, PaymentMode.Card, 1),
                    ("Uber from airport", 31.50m, bob.Id, ExpenseCategory.Transportation, PaymentMode.Cash, 0),
                    ("Fado show tickets", 80.00m, clara.Id, ExpenseCategory.Entertainment, PaymentMode.Card, 2),
                    ("Day trip to Sintra", 96.00m, alice.Id, ExpenseCategory.Travel, PaymentMode.Card, 2),
                    ("Supermarket for the apartment", 58.40m, jamie.Id, ExpenseCategory.Groceries, PaymentMode.Card, 1),
                    ("Last-night cocktails", 74.00m, bob.Id, ExpenseCategory.Dining, PaymentMode.Card, 3),
                };

        foreach (var (title, amount, paidById, category, paymentMode, dayOffset) in group3Expenses)
        {
            var expense = new ExpenseBuilder()
                .InGroup(group3.Id).Title(title).Amount(amount).PaidBy(paidById)
                .Date(tripStart.AddDays(dayOffset))
                .Category(category).PaymentMode(paymentMode)
                .Build();
            var share4 = Math.Round(amount / 4, 2, MidpointRounding.AwayFromZero);
            var remainder4 = amount - share4 * 4; // add remainder to first member to satisfy sum-to-total
            await AddExpenseWithSplitsAsync(context, expense, [
                (alice.Id, share4 + remainder4),
                (bob.Id, share4),
                (clara.Id, share4),
                (jamie.Id, share4),
            ]);
        }

        // ── Group 4: Friends Weekend (alias-mode, 3+2+1) ─────────────────────
        var group4 = new GroupBuilder()
            .Name("Friends Weekend").CreatedBy(alice.Id)
            .UseAliases(true).AliasSetupFinalized(true)
            .Build();
        context.Groups.Add(group4);
        await context.SaveChangesAsync();

        // Create 3 aliases: Trio (3), Pair (2), Tom singleton (1)
        var aliasA = new AliasBuilder().Group(group4.Id).Name("The Trio").Singleton(false).Build();
        var aliasB = new AliasBuilder().Group(group4.Id).Name("The Pair").Singleton(false).Build();
        var aliasC = new AliasBuilder().Group(group4.Id).Name("Tom").Singleton(true).Build();
        context.Aliases.AddRange(aliasA, aliasB, aliasC);
        await context.SaveChangesAsync();

        // 6 members, each linked to their alias
        context.GroupMembers.AddRange(
            new GroupMemberBuilder().Group(group4.Id).User(alice.Id).Role(GroupRole.Admin).Alias(aliasA.Id).Slot(1).Build(),
            new GroupMemberBuilder().Group(group4.Id).User(bob.Id).Role(GroupRole.Member).Alias(aliasA.Id).Slot(2).Build(),
            new GroupMemberBuilder().Group(group4.Id).User(clara.Id).Role(GroupRole.Member).Alias(aliasA.Id).Slot(3).Build(),
            new GroupMemberBuilder().Group(group4.Id).User(sam.Id).Role(GroupRole.Member).Alias(aliasB.Id).Slot(4).Build(),
            new GroupMemberBuilder().Group(group4.Id).User(jamie.Id).Role(GroupRole.Member).Alias(aliasB.Id).Slot(5).Build(),
            new GroupMemberBuilder().Group(group4.Id).User(tom.Id).Role(GroupRole.Member).Alias(aliasC.Id).Slot(6).Build()
        );
        await context.SaveChangesAsync();

        // 8 alias-split expenses, each split equally among the 3 aliases
        var group4Expenses =
            new (string Title, decimal Amount, int PaidById, int PaidByAliasId, int DayOffset,
                ExpenseCategory Category, PaymentMode PaymentMode)[]
            {
                ("Airbnb (2 nights)", 360.00m, alice.Id, aliasA.Id, -14, ExpenseCategory.Travel, PaymentMode.OnlineService),
                ("Groceries for the weekend", 84.30m, sam.Id, aliasB.Id, -13, ExpenseCategory.Groceries, PaymentMode.Card),
                ("Gas & tolls", 42.00m, tom.Id, aliasC.Id, -13, ExpenseCategory.Transportation, PaymentMode.Cash),
                ("Dinner out Saturday", 126.00m, clara.Id, aliasA.Id, -12, ExpenseCategory.Dining, PaymentMode.Card),
                ("Brunch Sunday", 57.00m, jamie.Id, aliasB.Id, -11, ExpenseCategory.Dining, PaymentMode.Card),
                ("Museum tickets", 33.00m, alice.Id, aliasA.Id, -11, ExpenseCategory.Entertainment, PaymentMode.OnlineService),
                ("Coffee & pastries", 18.00m, tom.Id, aliasC.Id, -11, ExpenseCategory.Dining, PaymentMode.Cash),
                ("Souvenir haul", 27.00m, bob.Id, aliasA.Id, -10, ExpenseCategory.Shopping, PaymentMode.Card),
            };

        foreach (var (title, amount, paidById, paidByAliasId, dayOffset, category, paymentMode) in group4Expenses)
        {
            var expense = new ExpenseBuilder()
                .InGroup(group4.Id).Title(title).Amount(amount)
                .PaidBy(paidById).PaidByAlias(paidByAliasId)
                .Date(today.AddDays(dayOffset))
                .Category(category).PaymentMode(paymentMode)
                .Build();
            var share = Math.Round(amount / 3, 2, MidpointRounding.AwayFromZero);
            var remainder = amount - share * 3; // add remainder to first alias to satisfy sum-to-total
            await AddExpenseWithAliasSplitsAsync(context, expense, [
                (aliasA.Id, share + remainder),
                (aliasB.Id, share),
                (aliasC.Id, share),
            ]);
        }

        logger.LogInformation("Demo data seeded");
    }

    private static async Task AddExpenseWithSplitsAsync(
        AppDbContext context,
        Expense expense,
        IEnumerable<(int UserId, decimal Amount)> splits)
    {
        context.Expenses.Add(expense);
        await context.SaveChangesAsync();
        foreach (var (userId, amount) in splits)
            context.ExpenseSplits.Add(
                new ExpenseSplit { ExpenseId = expense.Id, UserId = userId, SplitAmount = amount });
        await context.SaveChangesAsync();
    }

    private static async Task AddExpenseWithAliasSplitsAsync(
        AppDbContext context,
        Expense expense,
        IEnumerable<(int AliasId, decimal Amount)> splits)
    {
        context.Expenses.Add(expense);
        await context.SaveChangesAsync();
        foreach (var (aliasId, amount) in splits)
            context.ExpenseAliasSplits.Add(
                new ExpenseAliasSplit { ExpenseId = expense.Id, AliasId = aliasId, SplitAmount = amount });
        await context.SaveChangesAsync();
    }

    private sealed class AliasBuilder
    {
        private int _groupId;
        private string _name = "";
        private bool? _isSingleton;

        public AliasBuilder Group(int v) { _groupId = v; return this; }
        public AliasBuilder Name(string v) { _name = v; return this; }
        public AliasBuilder Singleton(bool v) { _isSingleton = v; return this; }
        public Alias Build() => new() { GroupId = _groupId, Name = _name, IsSingleton = _isSingleton };
    }

    private sealed class UserBuilder
    {
        private string _email = "", _firstName = "", _lastName = "", _hash = "";
        private GlobalRole _role = GlobalRole.BaseUser;

        public UserBuilder Email(string v)
        {
            _email = v;
            return this;
        }

        public UserBuilder Name(string first, string last)
        {
            _firstName = first;
            _lastName = last;
            return this;
        }

        public UserBuilder Hash(string v)
        {
            _hash = v;
            return this;
        }

        public UserBuilder Role(GlobalRole v)
        {
            _role = v;
            return this;
        }

        public User Build() => new()
            { Email = _email, FirstName = _firstName, LastName = _lastName, PasswordHash = _hash, GlobalRole = _role };
    }

    private sealed class GroupBuilder
    {
        private string _name = "";
        private int _createdBy;
        private bool _useAliases;
        private bool _aliasSetupFinalized;

        public GroupBuilder Name(string v)
        {
            _name = v;
            return this;
        }

        public GroupBuilder CreatedBy(int v)
        {
            _createdBy = v;
            return this;
        }

        public GroupBuilder UseAliases(bool v)
        {
            _useAliases = v;
            return this;
        }

        public GroupBuilder AliasSetupFinalized(bool v)
        {
            _aliasSetupFinalized = v;
            return this;
        }

        public Group Build() => new()
        {
            Name = _name, CreatedBy = _createdBy,
            UseAliases = _useAliases, AliasSetupFinalized = _aliasSetupFinalized
        };
    }

    private sealed class GroupMemberBuilder
    {
        private int _groupId, _userId;
        private GroupRole _role = GroupRole.Member;
        private int? _aliasId, _personSlot;

        public GroupMemberBuilder Group(int v)
        {
            _groupId = v;
            return this;
        }

        public GroupMemberBuilder User(int v)
        {
            _userId = v;
            return this;
        }

        public GroupMemberBuilder Role(GroupRole v)
        {
            _role = v;
            return this;
        }

        public GroupMemberBuilder Alias(int v)
        {
            _aliasId = v;
            return this;
        }

        public GroupMemberBuilder Slot(int v)
        {
            _personSlot = v;
            return this;
        }

        public GroupMember Build() => new()
        {
            GroupId = _groupId, UserId = _userId, Role = _role, AliasId = _aliasId, PersonSlot = _personSlot
        };
    }

    private sealed class ExpenseBuilder
    {
        private int _groupId, _paidBy;
        private string _title = "";
        private decimal _amount;
        private DateOnly _date;
        private ExpenseCategory _category;
        private PaymentMode _paymentMode;
        private int? _paidByAliasId;

        public ExpenseBuilder InGroup(int v)
        {
            _groupId = v;
            return this;
        }

        public ExpenseBuilder Title(string v)
        {
            _title = v;
            return this;
        }

        public ExpenseBuilder Amount(decimal v)
        {
            _amount = v;
            return this;
        }

        public ExpenseBuilder PaidBy(int v)
        {
            _paidBy = v;
            return this;
        }

        public ExpenseBuilder PaidByAlias(int v)
        {
            _paidByAliasId = v;
            return this;
        }

        public ExpenseBuilder Date(DateOnly v)
        {
            _date = v;
            return this;
        }

        public ExpenseBuilder Category(ExpenseCategory v)
        {
            _category = v;
            return this;
        }

        public ExpenseBuilder PaymentMode(PaymentMode v)
        {
            _paymentMode = v;
            return this;
        }

        public Expense Build() => new()
        {
            GroupId = _groupId, Title = _title, Amount = _amount,
            PaidBy = _paidBy, PaidByAliasId = _paidByAliasId,
            ExpenseDate = _date, Category = _category, PaymentMode = _paymentMode
        };
    }
}