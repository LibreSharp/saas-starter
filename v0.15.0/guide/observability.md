---
url: /saas-starter/v0.15.0/guide/observability.md
---
# Observability

::: tip What this page covers
Every choice of `--Persistence`, `--Auth`, `--IncludeTests` and `--Aspire`: a label says
which options a part is for. The copy in your app's `docs/` folder has only the parts for yours.
`ApiHost` stands for your app's name.
:::

## Health checks

* `/health/live`: the process is running.
* `/health/ready`: it can also reach PostgreSQL.

Point your host's or load balancer's health checks at them.

## Traces, metrics and logs

::: info Marten
The app records traces, metrics and logs with OpenTelemetry: HTTP requests, SQL commands,
Wolverine messages and handlers, Marten, and .NET runtime metrics
(`src/ApiHost/Observability/OpenTelemetrySetup.cs`). Nothing is sent anywhere until you set
`OTEL_EXPORTER_OTLP_ENDPOINT`.
:::

::: info EF Core
The app records traces, metrics and logs with OpenTelemetry: HTTP requests, SQL commands,
Wolverine messages and handlers, and .NET runtime metrics
(`src/ApiHost/Observability/OpenTelemetrySetup.cs`). Nothing is sent anywhere until you set
`OTEL_EXPORTER_OTLP_ENDPOINT`.
:::

::: info With Aspire
The Aspire AppHost shows all of this without any set-up ([how](./how-to/run-with-aspire.md)). Without
it, to see it locally in the standalone Aspire dashboard:
:::

::: info Without Aspire
To see it locally in the Aspire dashboard:
:::

```bash
docker compose --profile observability up -d     # dashboard on http://localhost:18888
OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317 dotnet run --project src/ApiHost
```

(`dotnet run` itself also reports to the dashboard, as `dotnet-cli`; the app is `ApiHost`.)

In production, point `OTEL_EXPORTER_OTLP_ENDPOINT` (and, if needed, `OTEL_EXPORTER_OTLP_HEADERS`)
at any OpenTelemetry backend, such as Grafana, Honeycomb or a self-hosted Jaeger. Sending the logs
off the server also keeps them safe if the server isn't. [Security](./security.md#security-events-in-the-logs)
lists the security events worth alerting on.

::: info With accounts

## Failed emails

Account emails are sent by a Wolverine handler and retried with growing delays if the mail
server fails. Emails that still fail end up in Wolverine's `wolverine_dead_letters` table, and
the failures are in the logs. Admins can replay them from the back office's **Failed messages**
once the cause is fixed.

A mail server that can't be reached at all (down, or no network) is handled differently: the
email is tried again after 1 second, 10 seconds and a minute, then goes back in the queue and the
queue stops for 5 minutes. A long outage doesn't use up every email's retries and fill the
dead-letter queue; the emails go out when the server is back. A server that answers and refuses one
email still fails that email alone.

## Failed messages: who looks at them

Delivery is at least once: a message can be handled more than once, so a handler must be safe to
repeat (the notification handler stores a notification under the message's own id, webhook
deliveries and Stripe events are recorded and skipped if already done). Give the dead-letter queue
(`wolverine_dead_letters`, the back office's **Failed messages**) an owner:

* Alert when it grows: count its rows (`select count(*) from wolverine_dead_letters`) in your
  monitoring, and alert on any rows older than a day. Wolverine deletes them after 10 days
  (`opts.Durability.DeadLetterQueueExpiration`), so look at them before then.
* Read each failure's exception before replaying; replay only once the cause is fixed.
* A message that is only useful for a short time (a reminder pushed to a browser) is not worth
  replaying late; discard it.
  :::
