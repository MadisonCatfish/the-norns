// Prints the full CREATE SQL that Payload's Drizzle schema implies, for one dialect, WITHOUT a DB connection.
// Usage: npx tsx src/scripts/schemaSql.ts postgres|sqlite > out.sql
// The DB URI is a dummy on purpose: this script never connects to any database.
const dialect = process.argv[2] === 'sqlite' ? 'sqlite' : 'postgres'
process.env.DATABASE_URI = dialect === 'postgres' ? 'postgres://nobody@127.0.0.1:1/none' : 'file:./.schema-dummy.db'
process.env.PAYLOAD_SECRET = process.env.PAYLOAD_SECRET || 'schema-dump-only'

const { getPayload } = await import('payload')
const config = (await import('../payload.config')).default
const payload = await getPayload({ config, disableDBConnect: true, disableOnInit: true } as any)
const db: any = payload.db
const kit = db.requireDrizzleKit()
let sql: string[]
if (dialect === 'postgres') {
  const cur = kit.generateDrizzleJson(db.schema)
  const prev = kit.generateDrizzleJson({})
  sql = await kit.generateMigration(prev, cur)
} else {
  const sk: any = await import('drizzle-kit/api') // the sqlite adapter's kit has no SQLite generators
  const cur = await sk.generateSQLiteDrizzleJson(db.schema)
  const prev = await sk.generateSQLiteDrizzleJson({})
  sql = await sk.generateSQLiteMigration(prev, cur)
}
process.stdout.write(sql.join(';\n') + ';\n')
process.exit(0)

export {}
