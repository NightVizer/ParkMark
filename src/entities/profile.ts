export type Profile = {
  id: string
  employeeId: string
  login: string
  firstName: string
  lastName: string
  middleName?: string | null
  role: string
  tags: string[]
}

export function isProfile(value: unknown): value is Profile {
  if (!value || typeof value !== 'object') return false
  const profile = value as Record<string, unknown>
  return (
    ['id', 'employeeId', 'login', 'firstName', 'lastName', 'role'].every(
      (key) => typeof profile[key] === 'string',
    ) &&
    (profile.middleName == null || typeof profile.middleName === 'string') &&
    Array.isArray(profile.tags) &&
    profile.tags.every((tag) => typeof tag === 'string')
  )
}

export function isAdministrator(profile: Profile | null): boolean {
  // The backend currently declares Role as a string without an enum.
  const role = profile?.role.toLowerCase()
  return role === 'admin' || role === 'administrator'
}
