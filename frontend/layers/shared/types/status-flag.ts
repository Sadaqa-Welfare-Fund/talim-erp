/**
 * An orthogonal state printed as a second chip beside a row's status chip —
 * overdue/blocked on a task, paused/delayed on a project. Server-computed and
 * rendered as given.
 */
export interface StatusFlag {
  label: string
  tone: 'warn' | 'danger'
}
