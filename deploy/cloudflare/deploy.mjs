// Deploys North Pole Mission Control to Cloudflare:
//   1. builds the React app for Cloudflare Pages,
//   2. builds the API image with the .NET SDK (no Docker needed) and pushes it to Cloudflare's registry,
//   3. deploys the Worker that runs the image as a Container,
//   4. deploys the Pages site, which forwards API and real-time traffic to that Worker.
//
// Usage (from deploy/cloudflare, after `npx wrangler login`):  npm run deploy
import { execFileSync } from 'node:child_process'
import { existsSync, readFileSync, writeFileSync } from 'node:fs'
import { dirname, join, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const here = dirname(fileURLToPath(import.meta.url))
const root = resolve(here, '../..')
const PAGES_PROJECT = 'northpole-hq'
const IMAGE_NAME = 'northpole-api'
const windows = process.platform === 'win32'

function run(command, args, options = {}) {
  console.log(`\n> ${command} ${args.join(' ')}`)
  return execFileSync(command, args, { stdio: 'inherit', shell: windows, ...options })
}

function capture(command, args, options = {}) {
  return execFileSync(command, args, { encoding: 'utf8', shell: windows, stdio: ['ignore', 'pipe', 'pipe'], ...options })
}

const wrangler = (args, options) => run('npx', ['wrangler', ...args], { cwd: here, ...options })

// --- 1. Web app ------------------------------------------------------------------------------
const dist = join(here, 'pages', 'dist')
if (!existsSync(join(root, 'web', 'node_modules'))) run('npm', ['ci'], { cwd: join(root, 'web') })
run('npx', ['vite', 'build', '--outDir', dist, '--emptyOutDir'], { cwd: join(root, 'web') })

// --- 2. API image ----------------------------------------------------------------------------
const tag = capture('git', ['rev-parse', '--short=12', 'HEAD'], { cwd: root }).trim()
const credentials = JSON.parse(
  capture('npx', ['wrangler', 'containers', 'registries', 'credentials', 'registry.cloudflare.com', '--push', '--json'], { cwd: here }),
)
const repository = `${credentials.account_id}/${IMAGE_NAME}`

// The registry password goes to the .NET SDK through its environment only. It is never printed.
run(
  'dotnet',
  [
    'publish', 'src/NorthPole.Api',
    '-c', 'Release',
    '-t:PublishContainer',
    '-p:ContainerRuntimeIdentifier=linux-x64',
    `-p:ContainerRegistry=${credentials.registry_host}`,
    `-p:ContainerRepository=${repository}`,
    `-p:ContainerImageTag=${tag}`,
  ],
  {
    cwd: root,
    env: {
      ...process.env,
      DOTNET_CONTAINER_PUSH_REGISTRY_UNAME: credentials.username,
      DOTNET_CONTAINER_PUSH_REGISTRY_PWORD: credentials.password,
    },
  },
)

// --- 3. Worker + Container -------------------------------------------------------------------
const template = readFileSync(join(here, 'worker', 'wrangler.jsonc'), 'utf8')
const generated = join(here, 'worker', 'wrangler.generated.jsonc')
writeFileSync(
  generated,
  template.replaceAll('ACCOUNT_ID', credentials.account_id).replaceAll('IMAGE_TAG', tag),
)
wrangler(['deploy', '--config', generated])

// --- 4. Pages site ---------------------------------------------------------------------------
const projects = capture('npx', ['wrangler', 'pages', 'project', 'list', '--json'], { cwd: here })
if (!JSON.parse(projects).some((p) => (p['Project Name'] ?? p.name) === PAGES_PROJECT)) {
  wrangler(['pages', 'project', 'create', PAGES_PROJECT, '--production-branch', 'main'], { cwd: join(here, 'pages') })
}
if (!existsSync(dist)) throw new Error('The web build is missing.')
wrangler(['pages', 'deploy', '--branch', 'main', '--commit-dirty=true'], { cwd: join(here, 'pages') })

console.log(`\nLive at https://${PAGES_PROJECT}.pages.dev (image ${repository}:${tag})`)
