// Lists the columns that the schema wants as jsonb (Payload richText) but prod still has as text / varchar.
// READ-ONLY on prod. Usage: node src/scripts/richTextColumns.cjs <schema-pg.sql from schemaSql.ts> [out.json]
// schemaDiff.cjs adds only; a column TYPE change (varchar → jsonb) is found here, then converted by publish/db_richtext.cjs.
const fs = require('fs'), path = require('path')
const { Client } = require(path.join(__dirname, '../../node_modules/pg'))
const [, , schemaFile, outFile] = process.argv
const env = fs.readFileSync(path.join(__dirname, '../../.env.production.local'), 'utf8')
const uri = (env.match(/^DATABASE_URI=["']?([^"'\r\n]+)/m) || [])[1]

// jsonb columns per table in the generated schema
const sql = fs.readFileSync(schemaFile, 'utf8').replace(/^[\s\S]*?(?=^CREATE )/m, '')
const want = []
for (const m of sql.matchAll(/CREATE TABLE "([^"]+)" \(([\s\S]*?)\n\);/g)) {
  for (const c of m[2].matchAll(/^\s*"([^"]+)" jsonb(?: DEFAULT ('(?:[^']|'')*'::jsonb))?( NOT NULL)?/gm))
    want.push({ table: m[1], column: c[1], default: c[2] || null, notNull: !!c[3] })
}

;(async () => {
  const c = new Client({ connectionString: uri, ssl: { rejectUnauthorized: false } })
  await c.connect()
  const rows = (await c.query(`select table_name t, column_name c, data_type d, is_nullable n from information_schema.columns where table_schema='public'`)).rows
  const prod = new Map(rows.map((r) => [`${r.t}.${r.c}`, r]))
  const change = [], missing = []
  for (const w of want) {
    const p = prod.get(`${w.table}.${w.column}`)
    if (!p) missing.push(w)
    else if (p.d !== 'jsonb') change.push({ ...w, from: p.d, prodNullable: p.n === 'YES' })
  }
  for (const x of change) console.log(`~ ${x.table}.${x.column}: ${x.from} -> jsonb${x.notNull ? ' NOT NULL' : ''}`)
  for (const x of missing) console.log(`? missing in prod: ${x.table}.${x.column}`)
  console.log(`${change.length} columns change type, ${missing.length} missing`)
  if (outFile) fs.writeFileSync(outFile, JSON.stringify(change, null, 2))
  await c.end()
})()
