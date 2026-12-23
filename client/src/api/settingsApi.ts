import { api } from './apiClient'

// The four time windows, named exactly as the server names them.
export type WindowType = 'Main' | 'Evening' | 'FridayAndHolidayEve' | 'SaturdayNight'

export interface TimeWindowSetting {
  type: WindowType
  startTime: string | null // "HH:mm:ss", or null when not set
  endTime: string | null
}

export interface HouseholdSettings {
  name: string
  city: string
  timeWindows: TimeWindowSetting[]
}

export async function getSettings(): Promise<HouseholdSettings> {
  const response = await api.get<HouseholdSettings>('/api/settings')
  return response.data
}

// Sends all four windows. A window sent with empty times is cleared on the server.
export async function saveSettings(settings: HouseholdSettings): Promise<HouseholdSettings> {
  const response = await api.put<HouseholdSettings>('/api/settings', settings)
  return response.data
}
