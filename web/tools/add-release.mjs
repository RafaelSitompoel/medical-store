// Daftarkan installer asli ke halaman Download.
//   node tools/add-release.mjs win-setup path/MedicalStore-Setup-x64.exe 1.0.0
import { createHash } from 'node:crypto'
import { copyFileSync, readFileSync, writeFileSync } from 'node:fs'
import { basename, dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'
import { PLATFORMS } from '../src/data/downloads.js'

const [id, file, version] = process.argv.slice(2)
const item = PLATFORMS.flatMap((p) => p.items).find((i) => i.id === id)
if (!item || !file || !version) throw new Error('Pakai: node tools/add-release.mjs <id> <file> <versi>')
if (!file.toLowerCase().endsWith(item.format.toLowerCase())) throw new Error(`File untuk ${id} harus ${item.format}`)

const dir = join(dirname(fileURLToPath(import.meta.url)), '..', 'public', 'downloads')
const data = readFileSync(file)
if (!data.length) throw new Error('File kosong')
const name = basename(file)
const manifest = JSON.parse(readFileSync(join(dir, 'manifest.json'), 'utf8'))
const sha256 = createHash('sha256').update(data).digest('hex')
const clash = Object.entries(manifest.releases).find(([k, r]) => k !== id && r.sha256 === sha256)
if (clash) throw new Error(`Isi file sama dengan rilis "${clash[0]}"`)
copyFileSync(file, join(dir, name))
manifest.releases[id] = {
  url: `/downloads/${name}`, fileName: name, version, size: data.length, sha256,
  date: new Date().toISOString().slice(0, 10),
}
writeFileSync(join(dir, 'manifest.json'), JSON.stringify(manifest, null, 2) + '\n')
console.log('Terdaftar:', manifest.releases[id])
