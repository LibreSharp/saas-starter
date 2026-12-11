---
url: /saas-starter/v0.13.1/guide/deploy-to-a-server.md
---
# Deploying ApiHost to a small server

::: tip What this page covers
Every choice of `--Persistence`, `--Auth`, `--IncludeTests` and `--Aspire`: a label says
which options a part is for. The copy in your app's `docs/` folder has only the parts for yours.
`ApiHost` stands for your app's name.
:::

This folder runs the app in production with Docker Compose: PostgreSQL, the app's container, and
[Caddy](https://caddyserver.com/) in front, which gets and renews an HTTPS certificate
automatically. A small VPS (1 vCPU, 1–2 GB of memory) from any provider is enough to start.

## What you need

* A Linux server with Docker and the Docker Compose plugin
  ([install guide](https://docs.docker.com/engine/install/)). Check with `docker compose version`.
* A domain name, with a DNS `A` (and, for IPv6, `AAAA`) record pointing at the server.
* Ports 80 and 443 open to the internet (Caddy needs port 80 to get the certificate). Keep every
  other port closed except SSH, for example with `ufw`:

  ```bash
  sudo ufw allow OpenSSH && sudo ufw allow 80,443/tcp && sudo ufw allow 443/udp && sudo ufw enable
  ```

## 1. Build the container image

On your machine (or in CI), from the repository root:

```bash
dotnet publish src/ApiHost -c Release /t:PublishContainer
```

This builds the React app, pre-generates Wolverine's code, and creates the image `apihost:latest`
in your local Docker, on Microsoft's ASP.NET Core runtime image. The app runs as a non-root user
on port 8080.

## 2. Get the image onto the server

Either copy it over SSH:

```bash
docker save apihost:latest | gzip | ssh you@your-server 'gunzip | docker load'
```

Or push it to a container registry and pull it there. For example, with the GitHub Container
Registry (after `docker login ghcr.io`):

```bash
dotnet publish src/ApiHost -c Release /t:PublishContainer \
  -p ContainerRegistry=ghcr.io -p ContainerRepository=your-org/apihost -p ContainerImageTag=1.0.0
```

and set `APP_IMAGE=ghcr.io/your-org/apihost:1.0.0` in `.env` on the server.

## 3. Configure and start it

Copy this folder to the server, create `.env` from the example, and fill it in:

::: code-group

```bash [With accounts]
scp -r deploy you@your-server:~/apihost
ssh you@your-server
cd ~/apihost
cp env.example .env
nano .env            # set DOMAIN and POSTGRES_PASSWORD (generate it with: openssl rand -base64 32)
                     # and JWT_SIGNING_KEY (openssl rand -base64 48), ADMIN_EMAIL, plus SMTP_* for account emails
docker compose up -d
```

```bash [Without accounts]
scp -r deploy you@your-server:~/apihost
ssh you@your-server
cd ~/apihost
cp env.example .env
nano .env            # set DOMAIN and POSTGRES_PASSWORD (generate it with: openssl rand -base64 32)
docker compose up -d
```

:::

Open `https://your-domain`. The first request can take a few seconds while Caddy gets the
certificate. `.env` holds secrets: keep it on the server only (it's in `.gitignore`).

Everything in `.env` reaches the app, so any other setting can go there too, written as in the
configuration table of the deployment page (`Legal__TermsUrl=/terms`).

The app creates and updates its database tables when it starts.

## Everyday tasks

| Task | Command (in the folder on the server) |
|---|---|
| See what's running | `docker compose ps` |
| Follow the app's log | `docker compose logs -f app` |
| Deploy a new version | Build and copy the image again (steps 1–2), then `docker compose up -d` |
| Back up the database | `docker compose exec -T postgres pg_dump -U apihost apihost \| gzip > backup-$(date +%F).sql.gz` |
| Restore a backup | `gunzip -c backup.sql.gz \| docker compose exec -T postgres psql -U apihost apihost` (into an empty database) |
| Back up uploaded files (local storage) | `docker run --rm -v apihost_app-files:/data -v "$PWD":/backup busybox tar czf /backup/files-$(date +%F).tar.gz -C /data .` |
| Restart everything | `docker compose restart` |

The files volume is named after the folder (`apihost_app-files` here; `docker volume ls` lists
it). With `STORAGE_PROVIDER=S3` or `AzureBlob`, files live with that provider instead, and only the
database needs backing up here.

Copy backups off the server, for example on a schedule with `cron` and `rsync` or your
provider's object storage. A backup that only lives on the same server isn't a backup.

## A new PostgreSQL major version

A newer major version (18 to 19, say) can't open the older one's data: its container stops at
startup and says so. The data is untouched, but move it across with a backup. **Before** changing
the image in `docker-compose.yml`:

```bash
docker compose stop app caddy
docker compose exec -T postgres pg_dump -U apihost apihost | gzip > before-upgrade.sql.gz
gunzip -t before-upgrade.sql.gz && ls -lh before-upgrade.sql.gz   # check it, and copy it off the server
docker compose down
```

Then put the new `docker-compose.yml` in place, replace the database volume (this deletes the old
data, so only with a good backup), and restore:

```bash
docker volume rm apihost_postgres-data   # named after the folder: see `docker volume ls`
docker compose up -d --wait postgres
gunzip -c before-upgrade.sql.gz | docker compose exec -T postgres psql -v ON_ERROR_STOP=1 -U apihost apihost
docker compose up -d
```

In development, if the old data doesn't matter, remove the volume and start again.

## Health and monitoring

* Caddy only sends traffic to the app while `/health/ready` answers (the app is up and can reach
  PostgreSQL). Point an uptime monitor at `https://your-domain/health/ready` too.
* To collect traces, metrics and logs, set `OTEL_EXPORTER_OTLP_ENDPOINT` (and
  `OTEL_EXPORTER_OTLP_HEADERS` if your provider needs a key) in `.env`. Any OpenTelemetry backend
  works.

## Troubleshooting

* **No HTTPS certificate:** check that DNS for `DOMAIN` points at this server
  (`dig +short your-domain`), that ports 80 and 443 are open, and read
  `docker compose logs caddy`.
* **The app keeps restarting:** read `docker compose logs app`. Missing or wrong settings in `.env`
  are the usual cause; the app refuses to start rather than run misconfigured.
* **`PublishContainer` says it can't find Docker:** check `docker version` works without `sudo`.
  If you were just added to the `docker` group, log out and back in, then run
  `dotnet build-server shutdown` so the build processes pick up the new group.
