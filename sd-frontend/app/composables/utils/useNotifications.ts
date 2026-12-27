export default function useNotifications() {
  const toast = useToast()
  // Not useI18n: this also runs in plugins, outside a component. Titles are read
  // when a toast is shown, so they follow a language switch.
  const { $i18n } = useNuxtApp()

  const showSuccess = (message: string, title: string = $i18n.t('toasts.titles.success')): void => {
    toast.add({
      title,
      description: message,
      color: 'success',
      duration: 4000,
      position: 'top-center',
    } as Parameters<typeof toast.add>[0])
  }

  const showError = (message: string, title: string = $i18n.t('toasts.titles.error')): void => {
    toast.add({
      title,
      description: message,
      color: 'error',
      duration: 4000,
      position: 'top-center',
    } as Parameters<typeof toast.add>[0])
  }

  const showWarning = (message: string, title: string = $i18n.t('toasts.titles.warning')): void => {
    toast.add({
      title,
      description: message,
      color: 'warning',
      duration: 4000,
      position: 'top-center',
    } as Parameters<typeof toast.add>[0])
  }

  const showInfo = (message: string, title: string = $i18n.t('toasts.titles.info')): void => {
    toast.add({
      title,
      description: message,
      color: 'info',
      duration: 4000,
      position: 'top-center',
    } as Parameters<typeof toast.add>[0])
  }

  return {
    showSuccess,
    showError,
    showWarning,
    showInfo,
  }
}
