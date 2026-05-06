# Demo 3 — Multi-Service with Docker Compose

## What this demo shows

- Switching from a single-container config to Docker Compose
- Adding Redis as a sidecar service
- The `cache` hostname resolving automatically inside the app container
- How Docker Compose service names become DNS names — zero config
- TTL-based caching as a real-world pattern everyone understands

## Live steps (~10 min)

### Setup (show the changes from Demo 2)

Point out the two changed files (no custom Dockerfile needed this time):
1. `.devcontainer/docker-compose.yml` — defines `app` and `cache` services
2. `.devcontainer/devcontainer.json` — switched from `image` to `dockerComposeFile`

Walk through `docker-compose.yml` — focus on:
- The `app` service: uses the same base image as Demo 1/2, mounts workspace, `sleep infinity`
- The `cache` service: `redis:7-alpine` — tiny image, starts in under a second
- `depends_on` with `condition: service_healthy` and `redis-cli ping` health check
- **"No passwords. No EULA. No 1.5 GB download. Just `redis:7-alpine`."**

Walk through `devcontainer.json` — same swap as before:
- `dockerComposeFile`, `service`, `workspaceFolder`
- Port 6379 forwarded alongside 8080

### Live rebuild and run

**Command Palette → Dev Containers: Rebuild and Reopen in Container**

While it builds (~30 sec — Redis Alpine is tiny):
- Talk about how Docker Compose networking works: every service name is a hostname
- `cache:6379` in the connection string — that's it, no IP addresses, no service discovery config

Once inside:
```bash
cd WeatherService
dotnet run
```

### The cache demo (the money shot)

In the browser / REST Client, hit `/weatherforecast` **twice quickly**:
- Watch the terminal: first hit says `[cache MISS]`, second says `[cache HIT] 28s remaining`
- The data is **identical** — same dates, same temperatures

Now open a second terminal and run:
```bash
redis-cli -h cache
> KEYS *
> GET weatherforecast
> TTL weatherforecast
```
See the raw JSON sitting in Redis. Watch `TTL` count down.

After 30 seconds (or hit `DELETE /weatherforecast/cache`), call GET again:
- Terminal shows `[cache MISS]` — fresh data, new random temperatures

Open the **Redis** extension panel in VS Code:
- Add connection: `localhost:6379` (no auth)
- Browse the key, see the TTL ticking down live

## Talking points

- "The service name IS the hostname. No DNS config, no service discovery, no environment variables for the host. That's Docker Compose networking."
- "Redis Alpine is 50 MB. It was ready before I finished my sentence."
- "This is a real caching pattern — any production API does exactly this."
- "Notice `appsettings.json` has `cache:6379`. That's the only config the app needs. Inside the container, that hostname just works."
- "Same trick works for PostgreSQL, RabbitMQ, Kafka, Elasticsearch — add a service, use its name as the host. Done."

## Architecture diagram

```
┌─ Docker Compose network ────────────────────────┐
│                                                  │
│  ┌─ app container ──────────────────────────┐   │
│  │  .NET 9 SDK                               │   │
│  │  VS Code Server                           │   │
│  │  Workspace mounted at /workspaces/...     │   │
│  │                                           │   │
│  │  Connects to cache:6379                   │   │
│  └───────────────────────────────────────────┘   │
│                                                  │
│  ┌─ cache container ────────────────────────┐   │
│  │  Redis 7 Alpine (~50 MB)                  │   │
│  │  Port 6379 forwarded to host              │   │
│  └───────────────────────────────────────────┘   │
│                                                  │
└──────────────────────────────────────────────────┘
        ↑
        VS Code Desktop / Browser (host machine)
        Port 8080 (API) and 6379 (Redis) forwarded
```

## Endpoints

| Method | Path | What it does |
|--------|------|-------------|
| `GET` | `/weatherforecast` | Returns cached forecasts (or generates + caches for 30s) |
| `DELETE` | `/weatherforecast/cache` | Busts the cache — next GET generates fresh data |

## Common questions to expect

- "Can I use PostgreSQL instead of Redis?" — Yes. `image: postgres:16`, set env vars for the password, connection string uses `postgres:5432`. Same pattern, zero extra config.
- "What about RabbitMQ, Kafka, etc.?" — Same. Add a service, use its name as the host.
- "Does this work on Apple Silicon?" — Redis Alpine has an ARM64 image. All devcontainer base images too.
- "Can I persist Redis data across rebuilds?" — Add a `volumes:` entry to the cache service. But for a dev container you usually don't want to.

