// Draws the preview pictures of previews.html:
// node draw.mjs <chrome-headless-shell.exe> <a Roblox version folder> <output folder> [name ...]
import { execFile } from 'node:child_process'
import { promisify } from 'node:util'
import { pathToFileURL } from 'node:url'
import { mkdtempSync, rmSync, mkdirSync } from 'node:fs'
import { join, dirname, resolve } from 'node:path'
import { tmpdir } from 'node:os'
import { fileURLToPath } from 'node:url'

const [chrome, client, out, ...names] = process.argv.slice(2)
const here = dirname(fileURLToPath(import.meta.url))
const wanted = names.length ? names : ['era-today', 'era-2024', 'era-2021', 'era-2018', 'era-2015', 'esc-current', 'esc-2020', 'esc-2023', 'esc-2015', 'hurt-new', 'hurt-old', 'inspect-new', 'inspect-old', 'home-new', 'home-old']
mkdirSync(out, { recursive: true })
await Promise.all(wanted.map(async id => {
  const profile = mkdtempSync(join(tmpdir(), 'previews-'))
  const page = pathToFileURL(join(here, 'previews.html'))
  page.search = new URLSearchParams({ id, client: pathToFileURL(client).href, previews: pathToFileURL(join(here, '../../src/Mimistrap/Assets/Previews')).href })
  await promisify(execFile)(chrome, ['--allow-file-access-from-files', '--hide-scrollbars', '--window-size=560,315', '--virtual-time-budget=3000', `--user-data-dir=${profile}`, `--screenshot=${resolve(out, id + '.png')}`, page.href])
  rmSync(profile, { recursive: true, force: true, maxRetries: 5 })
}))
