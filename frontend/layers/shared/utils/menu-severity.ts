/**
 * The leading-icon colour of a status-actions menu entry, by the transition's
 * severity: red for the destructive moves, amber for the restricting ones,
 * green for completion, muted for the rest. Applied per entry through the
 * item's `ui.itemLeadingIcon`, so the label keeps the menu's own colour.
 */
export function severityIconClass(severity?: string): string {
  switch (severity) {
    case 'danger': return 'text-rose-500'
    case 'warn': return 'text-amber-500'
    case 'success': return 'text-green-600'
    default: return 'text-surface-400'
  }
}
