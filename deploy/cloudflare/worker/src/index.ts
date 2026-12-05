import { Container, getContainer } from '@cloudflare/containers'

/**
 * The ASP.NET Core app, running as a Cloudflare Container. The workshop engine keeps live state
 * in memory, so there is exactly one instance and every request is routed to it.
 */
export class WorkshopContainer extends Container {
  defaultPort = 8080
  // Sleep after 15 minutes without requests. Open pages send a /health ping every minute.
  sleepAfter = '15m'
  envVars = {
    ASPNETCORE_HTTP_PORTS: '8080',
    TrustForwardedHeaders: 'true',
    Database__Provider: 'Sqlite',
    Database__ConnectionString: 'Data Source=/tmp/northpole.db',
  }
}

interface Env {
  WORKSHOP: DurableObjectNamespace<WorkshopContainer>
}

export default {
  async fetch(request, env): Promise<Response> {
    return getContainer(env.WORKSHOP, 'north-pole').fetch(request)
  },
} satisfies ExportedHandler<Env>
