import type { Category } from '~/types/domain'

// Global state for categories (singleton)
const globalCategories = ref<Category[]>([])
const globalIsLoading = ref(false)
const globalIsInitialized = ref(false)
let fetchPromise: Promise<void> | null = null

export default function useCategories() {
  const api = useApi()
  const { t } = useI18n()
  const { showError } = useNotifications()

  // Get available categories (singleton with auto-initialization)
  const fetchCategories = async () => {
    // If already initialized, return immediately
    if (globalIsInitialized.value) {
      return
    }

    // If already fetching, return the existing promise
    if (fetchPromise) {
      return fetchPromise
    }

    globalIsLoading.value = true
    fetchPromise = (async () => {
      try {
        const response = await api.get<Category[]>('/categories')
        if (response.success && response.data) {
          globalCategories.value = response.data
          globalIsInitialized.value = true
        }
      }
      catch (error: unknown) {
        showError(t('toasts.categories.loadFailed'))
        throw error
      }
      finally {
        globalIsLoading.value = false
        fetchPromise = null
      }
    })()

    return fetchPromise
  }

  // Auto-initialize on first use
  if (!globalIsInitialized.value && !fetchPromise) {
    fetchCategories()
  }

  // The API only knows English names, but its ids are fixed, so names are translated
  // by id. An id newer than this app has no translation and shows `apiName`.
  const getCategoryName = (
    categoryId: number,
    apiName = globalCategories.value.find(({ id }) => id === categoryId)?.name ?? t('common.unknown'),
  ): string => t(`categories.${categoryId}`, apiName)

  const categories = computed(() =>
    globalCategories.value.map(item => ({ ...item, name: getCategoryName(Number(item.id), item.name) })))

  return {
    categories,
    isLoading: readonly(globalIsLoading),
    fetchCategories,
    getCategoryName,
  }
}
