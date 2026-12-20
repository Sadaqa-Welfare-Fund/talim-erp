/** PrimeVue button severity → Nuxt UI color, for the few buttons whose severity is computed. */
export function toButtonColor(severity: string | undefined): 'primary' | 'neutral' | 'error' | 'warning' | 'success' | 'info' {
  switch (severity) {
    case 'secondary': return 'neutral'
    case 'danger':
    case 'error': return 'error'
    case 'warn': return 'warning'
    case 'success': return 'success'
    case 'info': return 'info'
    default: return 'primary'
  }
}
