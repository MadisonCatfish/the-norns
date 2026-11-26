// Compares the SQL from schemaSql.ts with a live Postgres (READ-ONLY queries) and prints only the ADDITIVE
// DDL that is missing: enum types / values, tables, columns, foreign keys, indexes. Never drops or alters.
// Usage: node src/scripts/schemaDiff.cjs <schema-pg.sql> <out-ddl.sql>   (URI from .env.production.local)
const fs = require('fs'), path = require('path')
const { Client } = require(path.join(__dirname, '../../node_modules/pg'))
const [, , schemaFile, outFile] = process.argv
const env = fs.readFileSync(path.join(__dirname, '../../.env.production.local'), 'utf8')
const uri = (env.match(/^DATABASE_URI=["']?([^"'\r\n]+)/m) || [])[1]
// Drop any log lines (Payload's logger writes to stdout) before the first statement, else it is not parsed.
const stmts = fs.readFileSync(schemaFile, 'utf8').replace(/^[\s\S]*?(?=^CREATE )/m, '').split(/;\s*\n/).map((s) => s.replace(/;+\s*$/, '').trim()).filter(Boolean)

;(async () => {
  const c = new Client({ connectionString: uri, ssl: { rejectUnauthorized: false } })
  await c.connect()
  const q = async (s, p) => (await c.query(s, p)).rows
  const cols = await q(`select table_name t, column_name c from information_schema.columns where table_schema='public'`)
  const tables = new Set(cols.map((r) => r.t))
  const colSet = new Set(cols.map((r) => `${r.t}.${r.c}`))
  const enums = await q(`select t.typname n, e.enumlabel v from pg_type t join pg_enum e on e.enumtypid=t.oid join pg_namespace s on s.oid=t.typnamespace where s.nspname='public'`)
  const enumVals = new Map()
  for (const r of enums) (enumVals.get(r.n) || enumVals.set(r.n, new Set()).get(r.n)).add(r.v)
  const cons = new Set((await q(`select conname from pg_constraint c join pg_namespace s on s.oid=c.connamespace where s.nspname='public'`)).map((r) => r.conname))
  const idx = new Set((await q(`select indexname from pg_indexes where schemaname='public'`)).map((r) => r.indexname))
  await c.end()

  const out = [], notes = []
  for (const s of stmts) {
    let m
    if ((m = s.match(/^CREATE TYPE "public"\."([^"]+)" AS ENUM\((.*)\)$/s))) {
      const vals = [...m[2].matchAll(/'([^']*)'/g)].map((x) => x[1])
      if (!enumVals.has(m[1])) out.push(s)
      else for (const v of vals) if (!enumVals.get(m[1]).has(v)) out.push(`ALTER TYPE "public"."${m[1]}" ADD VALUE IF NOT EXISTS '${v}'`)
    } else if ((m = s.match(/^CREATE TABLE "([^"]+)" \(\n?([\s\S]*)\)$/))) {
      const t = m[1]
      if (!tables.has(t)) { out.push(s); notes.push(`+ table ${t}`); continue }
      for (const line of m[2].split(/,\n/).map((x) => x.trim())) {
        const cm = line.match(/^"([^"]+)" (.+)$/)
        if (!cm || /^CONSTRAINT/.test(line)) continue
        if (colSet.has(`${t}.${cm[1]}`)) continue
        // new column on an existing table: keep the type and default, drop NOT NULL / PRIMARY KEY (rows exist)
        const def = cm[2].replace(/\s+NOT NULL/g, '').replace(/\s+PRIMARY KEY/g, '')
        out.push(`ALTER TABLE "${t}" ADD COLUMN IF NOT EXISTS "${cm[1]}" ${def}`)
        notes.push(`+ column ${t}.${cm[1]} ${def}`)
      }
    } else if ((m = s.match(/^ALTER TABLE "([^"]+)" ADD CONSTRAINT "([^"]+)"/))) {
      if (!cons.has(m[2])) out.push(s)
    } else if ((m = s.match(/^CREATE (?:UNIQUE )?INDEX (?:IF NOT EXISTS )?"([^"]+)"/))) {
      if (!idx.has(m[1])) out.push(s.replace(/^CREATE (UNIQUE )?INDEX (?:IF NOT EXISTS )?/, 'CREATE $1INDEX IF NOT EXISTS '))
    } else notes.push(`? not handled: ${s.slice(0, 90)}`)
  }
  // enum types must exist before tables that use them
  out.sort((a, b) => (/^(CREATE|ALTER) TYPE/.test(b) ? 1 : 0) - (/^(CREATE|ALTER) TYPE/.test(a) ? 1 : 0))
  fs.writeFileSync(outFile, out.join(';\n') + (out.length ? ';\n' : ''))
  console.log(notes.join('\n'))
  console.log(`\n${out.length} DDL statements -> ${outFile}`)
})().catch((e) => { console.error('ERROR', e.message); process.exit(1) })
