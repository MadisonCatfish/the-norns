import { APIError, type CollectionConfig, type PayloadRequest } from 'payload'
import { adminPanelAccess, isAdmin, isAdminField, isAdminOrSelf, isAdminUser, ROLES } from '../access/roles'

async function assertAnotherAdmin(req: PayloadRequest, id: number | string) {
  const { totalDocs } = await req.payload.count({
    collection: 'users',
    overrideAccess: true,
    req,
    where: { and: [{ role: { equals: 'admin' } }, { id: { not_equals: id } }] },
  })
  if (totalDocs === 0) throw new APIError('This is the last admin. Give another user the Admin role first.', 400, null, true)
}

export const Users: CollectionConfig = {
  slug: 'users',
  admin: {
    group: 'Administration',
    useAsTitle: 'email',
    defaultColumns: ['email', 'role', 'updatedAt'],
    // Editors still open their own account from the avatar menu; the list is for admins.
    hidden: ({ user }) => !isAdminUser(user as any),
  },
  auth: true,
  access: {
    admin: adminPanelAccess,
    create: isAdmin,
    read: isAdminOrSelf,
    update: isAdminOrSelf,
    delete: isAdmin,
    unlock: isAdmin,
  },
  hooks: {
    beforeChange: [
      // The first user of an empty database is the admin (also the "Create first user" screen).
      async ({ data, operation, originalDoc, req }) => {
        if (operation === 'create') {
          const { totalDocs } = await req.payload.count({ collection: 'users', overrideAccess: true, req })
          if (totalDocs === 0) data.role = 'admin'
        }
        // Keep at least one admin: no one can demote the last admin.
        if (operation === 'update' && originalDoc?.role === 'admin' && data.role && data.role !== 'admin') {
          await assertAnotherAdmin(req, originalDoc.id)
        }
        return data
      },
    ],
    beforeDelete: [
      async ({ id, req }) => {
        const doc = await req.payload.findByID({ collection: 'users', id, overrideAccess: true, req, depth: 0 })
        if (doc?.role === 'admin') await assertAnotherAdmin(req, id)
      },
    ],
  },
  fields: [
    // Email added by default
    {
      name: 'role',
      type: 'select',
      label: 'Role',
      required: true,
      defaultValue: 'editor',
      saveToJWT: true,
      options: ROLES.map((r) => ({ label: r === 'admin' ? 'Admin' : 'Editor', value: r })),
      access: {
        // Only an admin gives or changes a role: an editor cannot raise their own.
        create: isAdminField,
        update: isAdminField,
      },
      admin: {
        position: 'sidebar',
        description:
          'Admin: everything, including users, Site Settings and deploy. Editor: page texts, FAQ, releases, roadmap and media.',
      },
    },
  ],
  versions: false,
}
