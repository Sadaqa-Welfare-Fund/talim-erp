export interface MeTaskDueSoon {
  id: string
  title: string
  dueAt: string
  priority: string
  status: string
}

export interface MeProjectDueSoon {
  id: string
  title: string
  endDate: string
  status: string
}

export interface MeCampaignDueSoon {
  id: string
  name: string
  endDate: string
  status: string
}

export interface MeTaskOverview {
  open: number
  overdue: number
  blocked: number
  dueSoonCount: number
  dueSoon: MeTaskDueSoon[]
  overdueItems: MeTaskDueSoon[]
}

export interface MeProjectOverview {
  total: number
  active: number
  delayed: number
  dueSoonCount: number
  dueSoon: MeProjectDueSoon[]
}

export interface MeCampaignOverview {
  total: number
  active: number
  delayed: number
  dueSoonCount: number
  dueSoon: MeCampaignDueSoon[]
}

export interface MeOverview {
  generatedAt: string
  tasks: MeTaskOverview
  projects: MeProjectOverview
  campaigns: MeCampaignOverview
}
