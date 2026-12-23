# releaseforge-api

ASP.NET Core API for ReleaseForge. The deployment tracker lives under
`/api/deployment-tracker`; its emails are written to an outbox in the same
transaction as the change and sent by a background worker.

## Requirements

- .NET SDK 10 (the projects target `net10.0`)
- Node.js 20 or newer and npm
- PostgreSQL 16 (or run it with Docker)
- Ollama for the AI features (optional for non-AI features)
- The `dotnet-ef` tool: `dotnet tool install --global dotnet-ef`

## Run locally

Start the database:

```bash
# from the repository root, starts PostgreSQL on localhost:5432
docker compose up -d
```

Update the database schema and start the API on `http://localhost:5273`:

```bash
cd releaseforge-api
dotnet restore
dotnet ef database update --project src/ReleaseForge.Infrastructure --startup-project src/ReleaseForge.Api
dotnet run --project src/ReleaseForge.Api
```

Start the web app on `http://localhost:3000` in a second terminal:

```bash
cd releaseforge-web
npm install
# point the web app at the API port (default fallback is http://localhost:5301)
NEXT_PUBLIC_API_URL=http://localhost:5273 npm run dev
```

On Windows PowerShell, set the variable first:

```powershell
$env:NEXT_PUBLIC_API_URL = "http://localhost:5273"
npm run dev
```

Start Ollama for triage and the assistant:

```bash
ollama serve
ollama pull llama3.2:3b
```

Run the local mail sink (for tracker email tests):

```bash
cd releaseforge-api
node tools/smtp-sink.mjs 2525 ./smtp-out
```

Run the API tests and the web typecheck:

```bash
cd releaseforge-api
dotnet test tests/ReleaseForge.Application.Tests/ReleaseForge.Application.Tests.csproj

cd ../releaseforge-web
node node_modules/typescript/bin/tsc --noEmit
```

Build for release:

```bash
# API
cd releaseforge-api
dotnet build src/ReleaseForge.Api/ReleaseForge.Api.csproj -c Release

# Web
cd ../releaseforge-web
npm run build
```

Useful overrides for local tests (use another port and database to keep dev data safe):

```bash
export ASPNETCORE_URLS=http://127.0.0.1:5302
export ConnectionStrings__DefaultConnection="Host=localhost;Database=releaseforge_smoke;Username=postgres;Password=postgres"
dotnet run --no-build --configuration Release --project src/ReleaseForge.Api
```

## Local AI assistant (Ollama)

The app has a global assistant button ("Ask AI") on every page. It answers questions about all features: products, services, environments, releases, deployments, deployment requests, deployment trackers, email outbox rows and users. The API endpoint is `POST /api/assistant/chat` with body `{ "question": "...", "history": [{ "role": "user", "content": "..." }] }` (history is optional).

It uses a local Ollama server. No cloud key is needed.

1. Install Ollama from https://ollama.com and start it: `ollama serve`.
2. Pull a model: `ollama pull llama3.2:3b` (or `qwen2.5:7b` for better answers).
3. Set the config in `appsettings.json` or env vars:
   - `Ai:BaseUrl` -> `Ai__BaseUrl` (default `http://localhost:11434`)
   - `Ai:Model` -> `Ai__Model` (default `llama3.2:3b`)

The assistant reads the database on each question and sends a text snapshot to the model. The snapshot includes a short feature guide and the key error lines of failed deployment logs with secret values masked. It does not write data. If Ollama is down, the reply tells you so. The same `IAiClient` also handles deployment failure triage.

## Database commands

```bash
# create or update the schema
dotnet ef database update --project src/ReleaseForge.Infrastructure --startup-project src/ReleaseForge.Api

# add a migration after a model change
dotnet ef migrations add <Name> --project src/ReleaseForge.Infrastructure --startup-project src/ReleaseForge.Api

# list migrations
dotnet ef migrations list --project src/ReleaseForge.Infrastructure --startup-project src/ReleaseForge.Api
```

## Deployment tracker configuration

All keys live in `src/ReleaseForge.Api/appsettings.json`. Keep credentials out of
that file: set them with environment variables (`Smtp__Password`) or
`dotnet user-secrets`.

| Key | Default | Meaning |
| --- | --- | --- |
| `Smtp:Host` | `localhost` | SMTP server host name. |
| `Smtp:Port` | `587` | SMTP port. |
| `Smtp:UseStartTls` | `true` | Use STARTTLS. Set `false` for a local sink. |
| `Smtp:User` | empty | SMTP user name. Empty means no authentication. |
| `Smtp:Password` | empty | SMTP password. Set from user-secrets or an environment variable only. |
| `Smtp:FromAddress` | `deployments@releaseforge.local` | Sender address. Its domain is the default Message-ID domain. |
| `Smtp:FromName` | `ReleaseForge Deployments` | Sender display name. |
| `Smtp:Enabled` | `false` | `false` logs the mail instead of sending it. Keep `false` in dev. |
| `Smtp:TimeoutSeconds` | `20` | SMTP connection timeout. |
| `App:PublicBaseUrl` | `http://localhost:3000` | Base URL for tracker links, attachment links and the "View full update" link. |
| `DeploymentTracker:Email:EmailOnEdit` | `false` | Send a new mail into the thread when an update is edited. |
| `DeploymentTracker:Email:MessageIdDomain` | sender domain | Domain used in generated Message-IDs. |
| `DeploymentTracker:Email:DefaultRecipients:To` | `[]` | Default To addresses copied onto a new tracker when the request names none. |
| `DeploymentTracker:Email:DefaultRecipients:Cc` | `[]` | Default Cc addresses for a new tracker. |
| `DeploymentTracker:Attachments:MaxFileSizeBytes` | `5242880` | Per-file limit (5 MB). |
| `DeploymentTracker:Attachments:MaxFilesPerUpdate` | `5` | File limit per update. |

## SMTP setup

Development (log only, no mail leaves the machine):

```json
"Smtp": { "Enabled": false }
```

Test or staging with a real SMTP server:

```bash
export Smtp__Host=smtp.example.com
export Smtp__Port=587
export Smtp__UseStartTls=true
export Smtp__User=apikey
export Smtp__Password=...          # or: dotnet user-secrets set "Smtp:Password" "..."
export Smtp__FromAddress=deployments@example.com
export Smtp__FromName="ReleaseForge Deployments"
export Smtp__Enabled=true
export App__PublicBaseUrl=https://releaseforge.example.com
```

Handlers never call SMTP. The `EmailOutboxWorker` polls pending rows every 15
seconds, locks each row with `FOR UPDATE SKIP LOCKED`, sends at most one thread
mail per tracker per tick (so update N+1 never overtakes N), retries with
1/5/15/60 minute backoff, and marks a row `Failed` after 5 attempts.

## Add or remove a recipient

Recipients can be changed from the deployment detail page (Add recipient /
remove button) by Admin, DevOps or ReleaseManager. The same is available through
the API:

```bash
# Add a To or Cc recipient (duplicates are ignored)
curl -X POST "http://localhost:5273/api/deployment-tracker/{trackerId}/recipients" \
  -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"email":"qa@example.com","type":"To"}'

# Remove a recipient
curl -X DELETE "http://localhost:5273/api/deployment-tracker/{trackerId}/recipients/{recipientId}" \
  -H "Authorization: Bearer $TOKEN"
```

Pending mails of that tracker, including the reminder, are redirected to the
new list. Default recipients for new trackers come from
`DeploymentTracker:Email:DefaultRecipients:To` / `:Cc` in configuration. Example:

```json
"DeploymentTracker": {
  "Email": {
    "DefaultRecipients": {
      "To": ["qa@example.com"],
      "Cc": ["audit@example.com"]
    }
  }
}
```

## Run the local SMTP sink

`tools/smtp-sink.mjs` is a small SMTP server that accepts mail and writes each
message to a `.eml` file. It never forwards anything.

```bash
node tools/smtp-sink.mjs 2525 ./smtp-out
```

Then point the API at it:

```bash
export Smtp__Host=127.0.0.1
export Smtp__Port=2525
export Smtp__UseStartTls=false
export Smtp__User=
export Smtp__Password=
export Smtp__Enabled=true
```

Each received message is saved as `./smtp-out/001.eml`, `002.eml`, and so on.
If you prefer a UI, smtp4dev or MailHog work the same way: set `Smtp:Host` and
`Smtp:Port` to the sink and `Smtp:UseStartTls` to `false`.

## Deployment tracker endpoints

| Method | Route | Who | Purpose |
| --- | --- | --- | --- |
| `GET` | `/api/deployment-tracker?status=` | signed in | List trackers, optional status filter. |
| `POST` | `/api/deployment-tracker` | Admin, DevOps, ReleaseManager | Create a tracker and queue the reminder. |
| `GET` | `/api/deployment-tracker/{id}` | signed in | Detail with updates, attachments and recipients. |
| `PUT` | `/api/deployment-tracker/{id}/schedule` | Admin, DevOps, ReleaseManager | Move a scheduled tracker; recomputes the reminder. |
| `POST` | `/api/deployment-tracker/{id}/start` | Admin, DevOps, ReleaseManager | Start the deployment; first thread mail. |
| `POST` | `/api/deployment-tracker/{id}/close` | Admin, DevOps, ReleaseManager | Close as `Success`, `Failed` or `RolledBack`; final thread mail. |
| `POST` | `/api/deployment-tracker/{id}/updates` | Admin, DevOps, QA, Developer, ReleaseManager | Add an update (multipart with optional files). |
| `PUT` | `/api/deployment-tracker/updates/{updateId}` | author, DevOps, Admin | Edit an update; no mail unless `EmailOnEdit` is true. |
| `POST` | `/api/deployment-tracker/attachments` | contributors | Upload one file (for inline editor images). |
| `GET` | `/api/deployment-tracker/attachments/{attachmentId}/content` | signed in | Download an attachment. |
| `DELETE` | `/api/deployment-tracker/attachments/{attachmentId}` | contributors | Soft delete an attachment. |
| `GET` | `/api/deployment-tracker/{id}/email-preview?seq=N` | signed in | Preview a mail from the shared builder. |

The reminder mail ("Upcoming Deployment Notification") is due 10 minutes before
`ScheduledAtUtc`. It is separate from the thread and unique per tracker. Thread
mails use the constant subject `Deployment: <Name>`; the first mail becomes the
thread root (`ThreadRootMessageId`), later mails set `In-Reply-To` and
`References` to it.
