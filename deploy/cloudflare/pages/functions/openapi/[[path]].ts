import { forward, type Env } from '../../lib/forward'

export const onRequest: PagesFunction<Env> = ({ request, env }) => forward(request, env.API)
