// LOCAL SQLite only: turns the plain strings in the rich text columns into Lexical JSON (same shape as toLexical).
// Usage: npx tsx src/scripts/richTextLocal.ts <columns.json from richTextColumns.cjs> [--commit]
// Values that already are Lexical JSON are left alone. Back up payload.db first.
import fs from 'fs'
import { createClient } from '@libsql/client'
import { toLexical } from '../lib/lexical'

const [file, flag] = process.argv.slice(2)
const env = fs.readFileSync('.env', 'utf8')
const uri = (env.match(/^DATABASE_URI=["']?([^"'\r\n]+)/m) || [])[1] || ''
if (!uri.startsWith('file:')) throw new Error('not a local SQLite DATABASE_URI')
const cols: { table: string; column: string }[] = JSON.parse(fs.readFileSync(file, 'utf8'))
const db = createClient({ url: uri })
const commit = flag === '--commit'

let changed = 0, skipped = 0, missing = 0
const tx = await db.transaction('write')
try {
  for (const { table, column } of cols) {
    const has = (await tx.execute(`pragma table_info("${table}")`)).rows.some((r: any) => r.name === column)
    if (!has) { missing++; console.log(`? no column ${table}.${column}`); continue }
    const rows = (await tx.execute(`select rowid as rid, "${column}" as v from "${table}" where "${column}" is not null`)).rows as any[]
    for (const r of rows) {
      const v = String(r.v)
      if (v.startsWith('{"root"')) { skipped++; continue }
      await tx.execute({ sql: `update "${table}" set "${column}" = ? where rowid = ?`, args: [JSON.stringify(toLexical(v)), r.rid] })
      changed++
    }
  }
  if (commit) await tx.commit(); else await tx.rollback()
  console.log(`${commit ? 'COMMITTED' : 'DRY RUN'}: ${changed} values converted, ${skipped} already Lexical, ${missing} columns missing`)
} catch (e) {
  await tx.rollback(); throw e
}
export {}
