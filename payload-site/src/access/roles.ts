import type { Access, FieldAccess, PayloadRequest } from 'payload'

// Two roles. admin: everything (users, site settings, deploy). editor: page texts, FAQ, releases, roadmap, media.
// A user with no role gets no write access and cannot open the admin panel.
export const ROLES = ['admin', 'editor'] as const
export type Role = (typeof ROLES)[number]

type MaybeUser = { role?: string | null } | null | undefined

export const hasRole = (user: MaybeUser, ...roles: Role[]): boolean =>
  !!user && typeof user.role === 'string' && (roles as string[]).includes(user.role)

export const isAdminUser = (user: MaybeUser) => hasRole(user, 'admin')
export const isStaffUser = (user: MaybeUser) => hasRole(user, 'admin', 'editor')

export const anyone: Access = () => true
export const isAdmin: Access = ({ req }) => isAdminUser(req.user)
export const isStaff: Access = ({ req }) => isStaffUser(req.user)

// Admin: every user. Others: only their own account.
export const isAdminOrSelf: Access = ({ req }) => {
  if (isAdminUser(req.user)) return true
  if (!req.user) return false
  return { id: { equals: req.user.id } }
}

export const isAdminField: FieldAccess = ({ req }) => isAdminUser(req.user)

// Staff can write content; reads stay public.
export const contentAccess = {
  read: anyone,
  create: isStaff,
  update: isStaff,
  delete: isStaff,
  readVersions: isStaff,
}

export const globalContentAccess = {
  read: anyone,
  update: isStaff,
  readVersions: isStaff,
}

export const adminPanelAccess = ({ req }: { req: PayloadRequest }) => isStaffUser(req.user)
