# api-stressor

[![CI](https://github.com/lgamorim/api-stressor/actions/workflows/ci.yml/badge.svg?branch=master)](https://github.com/lgamorim/api-stressor/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/lgamorim/api-stressor?include_prereleases)](https://github.com/lgamorim/api-stressor/releases)
[![License](https://img.shields.io/github/license/lgamorim/api-stressor)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)

A command-line tool for stress testing HTTP API endpoints. It sends repeated requests at a configurable rate using a JSON payload file, then reports success, failure, and response-time statistics.

## Installation

Download the latest release for your platform from [GitHub Releases](https://github.com/lgamorim/api-stressor/releases). To cut a release, bump `<Version>` in `Directory.Build.props` on `master` first, then push a tag `v` plus that version (for example `v1.0.0-beta.2`). The release workflow fails if the tag does not match the project version.

| Platform | Archive |
|----------|---------|
| Windows x64 | `stressor-{version}-win-x64.zip` |
| Linux x64 | `stressor-{version}-linux-x64.zip` |

Each release also ships `SHA256SUMS` with SHA-256 digests for the platform zips. Verify a download before extracting, for example on Linux:

```bash
sha256sum -c SHA256SUMS
```

Extract the zip and run the executable. Self-contained builds include the .NET runtime — you do not need the SDK installed on the target machine.

```powershell
# Windows
./stressor.exe --help
```

```bash
# Linux
chmod +x stressor
./stressor --help
```

## Running from source

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) or later

### Running the app

From the repository root:

```powershell
dotnet run --project src/Stressor.App -- `
  [--config <path-to-scenario.json>] `
  --url <endpoint-url> `
  --payload <path-to-payload.json> `
  --requests <count> `
  --interval <duration> `
  [--method <http-verb>] `
  [--auth <authorization-header-value>] `
  [--header <name-value>] `
  [--headers <path-to-headers.json>] `
  [--expect-status <code>] `
  [--report <path-to-report.json>] `
  [--load <gentle-pacing|fixed-rate|batch>] `
  [--batch <count>] `
  [--timeout <duration>] `
  [--cycles <count>] `
  [--duration <duration>] `
  [--warmup <duration>] `
  [--cycle-interval <duration>] `
  [--progress] `
  [--dry-run] `
  [--verbose <failures|full>]
```

You can also build and run the executable directly:

```powershell
dotnet build src/Stressor.App
./src/Stressor.App/bin/Debug/net10.0/stressor.exe --url ... --payload ... --requests ... --interval ...
```

## Getting help

Pass `--help` (or `-h`) to print usage information. This includes all command-line options, examples, supported HTTP methods, interval formats, authentication notes, and exit codes. No other arguments are required.

Pass `--version` to print the application version. Local and CI builds include the Git commit hash after a `+` (for example `1.0.0-beta+abc123…`); release zip binaries print the version alone (for example `1.0.0-beta`).

```powershell
dotnet run --project src/Stressor.App -- --help
dotnet run --project src/Stressor.App -- --version
```

When running the built executable:

```powershell
./src/Stressor.App/bin/Debug/net10.0/stressor.exe --help
```

## Command-line options

| Option | Short | Required | Description |
|--------|-------|----------|-------------|
| `--config` | `-f` | No | Path to a JSON scenario config file (see below) |
| `--url` | `-u` | Yes* | Full URL of the API endpoint (must start with `http://` or `https://`) |
| `--payload` | `-p` | Yes* | Path to a JSON payload file (single body or multi-payload envelope) |
| `--requests` | `-r` | Yes* | Number of requests to send per cycle |
| `--interval` | `-i` | Yes* | Delay between consecutive request starts (see formats and load modes below) |
| `--method` | `-m` | No | HTTP method to use (default: `POST`) |
| `--auth` | `-a` | No | Authorization header value sent with each request (e.g. `Bearer <token>`) |
| `--header` | `-H` | No | Request header in `Name: Value` format (repeatable) |
| `--headers` | | No | Path to a JSON file of HTTP header name/value pairs |
| `--expect-status` | | No | HTTP status code that counts as success (repeatable; comma-separated allowed) |
| `--report` | | No | Path to write a JSON session report after completion |
| `--load` | `-l` | No | Load handling mode: `gentle-pacing` (default), `fixed-rate`, or `batch` |
| `--batch` | `-b` | No | Max parallel requests per wave (default: `1`; use with `--load batch`) |
| `--timeout` | `-t` | No | Per-request timeout (default: `100s`; same formats as `--interval`) |
| `--cycles` | `-c` | No | Number of cycles to run (default: `1`; mutually exclusive with `--duration`) |
| `--duration` | | No | Wall-clock session duration (alternative to `--cycles`; same formats as `--interval`) |
| `--warmup` | | No | Warm-up phase duration before the measured session (same formats as `--interval`; results excluded from exit code and JSON outcomes) |
| `--cycle-interval` | | No | Minimum wait after a cycle completes before the next cycle starts (default: `0s`; same formats as `--interval`) |
| `--progress` | | No | Print session-wide progress lines instead of per-cycle summaries (ignored when `--verbose` is active) |
| `--dry-run` | | No | Validate URL, payload, and options; print the resolved plan without sending requests |
| `--verbose` | `-v` | No | Per-request output mode: `failures` (detail only on errors) or `full` (detail on every request) |
| `--help` | `-h` | No | Show usage information and exit |
| `--version` | | No | Print application version and exit |

\* `--url`, `--payload`, `--requests`, and `--interval` are required on the command line unless all are provided by `--config`.

### Scenario config file

Use `--config` to load settings from a JSON file instead of repeating long command lines. CLI flags override values from the config file only when you explicitly pass them, including replacing `cycles` with `--duration` or `duration` with `--cycles` when the two are mutually exclusive.

Example `scenario.json`:

```json
{
  "url": "https://api.example.com/orders",
  "payload": "./payload.json",
  "method": "POST",
  "requests": 10,
  "interval": "1s",
  "cycles": 60,
  "auth": "Bearer ${API_TOKEN}",
  "headers": {
    "X-Tenant-Id": "acme",
    "Accept": "application/json"
  },
  "expectStatus": [200, 201, 204],
  "report": "./results/session-report.json",
  "verbose": "failures",
  "load": "gentle-pacing",
  "batch": 1,
  "timeout": "100s",
  "cycleInterval": "0s",
  "progress": true,
  "dryRun": false
}
```

For a soak test, use `"duration": "5m"` instead of `"cycles"` (the two are mutually exclusive).

Optional `"warmup": "30s"` runs a warm-up phase before the measured session using the same load, rate, and headers. Warm-up totals appear in the console and JSON report but do not affect exit code or measured-session statistics.

Run with:

```powershell
dotnet run --project src/Stressor.App -- --config ./scenario.json
```

Override a single value from the command line:

```powershell
dotnet run --project src/Stressor.App -- --config ./scenario.json --cycles 10
```

Property names use camelCase. Duration fields use the same formats as `--interval`. Paths in `payload` are resolved relative to the config file's directory.

### Supported HTTP methods

`GET`, `POST`, `PUT`, `PATCH`, `DELETE`, `HEAD`, `OPTIONS`

For `POST`, `PUT`, and `PATCH`, the JSON payload file is sent as the request body. For other methods, the payload file is still required and validated, but no body is attached to the request.

### Authentication

Use `--auth` when the API requires an `Authorization` header. Pass the full header value; the tool does not add a scheme for you. Prefer `${NAME}` placeholders (resolved at startup) over literal tokens on the command line—literal values can appear in shell history and process listings.

```powershell
--auth 'Bearer ${API_TOKEN}'
```

If `--auth` is omitted, no authorization header is sent.

### Custom HTTP headers

Send additional headers with `--header` (repeatable), `--headers` (JSON file), or a `headers` object in the scenario config.

```powershell
--header 'X-Api-Key: ${API_KEY}' `
--headers ./extra-headers.json
```

Headers file example (`extra-headers.json`):

```json
{
  "X-Correlation-Id": "run-42"
}
```

Merge precedence (lowest to highest): scenario `headers` → `--headers` file → each `--header` → `--auth` (which sets `Authorization` last).

Header names must be valid HTTP tokens. Values may use `${ENV}` and `{{built-in}}` placeholders; validation runs after substitution (with your environment and sample built-in values), the same way URLs are checked. Invalid names, values, or placements fail at startup with exit code `1`, including under `--dry-run`.

- `Content-Type` must be a valid media type after substitution. On POST, PUT, and PATCH it overrides the default `application/json` body type.
- For POST, PUT, and PATCH, content-related headers (`Content-Encoding`, `Content-Language`, `Content-Disposition`, `Content-Location`, `Content-MD5`, `Content-Range`, `Expires`, `Last-Modified`, `Allow`, and `Content-Type`) are sent on the request body, not as generic request headers.
- For methods without a request body (GET, HEAD, DELETE, OPTIONS), any content-related header or `Content-Type` is rejected and names the header.
- `Content-Length` cannot be set as a custom header.
- A headers JSON file cannot list the same header twice with names that differ only in letter case.

### Expected status codes

By default, any **2xx** response counts as success. Use `--expect-status` (repeatable) or `expectStatus` in the scenario config to define a custom set of success codes.

```powershell
--expect-status 200 `
--expect-status 201,204
```

Explicit CLI flags replace the config list when provided. Status codes must be integers from 100 to 599. This is useful for strict contract tests (only `200`) or negative-path checks where a specific `4xx` is the expected outcome.

### JSON report export

Write a machine-readable session report with `--report` or `report` in the scenario config:

```powershell
--report ./results/session-report.json
```

The report includes session metadata, redacted configuration (no auth or header values; `configuration.url` masks userinfo and every query value while keeping parameter names), summary counts, latency percentiles, measured-session throughput (`requestsPerSecond`, optional `wavesPerSecond` in batch mode, and `elapsedMs`), and per-request outcomes. It is written after every run, including partial or cancelled sessions. Use it in CI to assert on `exitCode`, failure counts, or latency thresholds.

### Interval formats

The `--interval` value can be written in several ways:

- Seconds: `1s`, `2.5s`
- Milliseconds: `500ms`, `250ms`
- Standard time span: `00:00:01`, `00:00:00.500`

The `--timeout` and `--cycle-interval` values use the same formats (`--timeout` default: `100s`; `--cycle-interval` default: `0s`).

## How load is applied

Use `--load` to choose how requests are scheduled. Each **cycle** sends `--requests` calls. Use `--interval` for spacing within a cycle. Use `--cycle-interval` for an optional rest between cycles (default `0s`, which keeps pacing continuous across cycle boundaries).

For cycle-limited sessions, the total number of requests is:

```
requests × cycles
```

Use `--duration` instead of `--cycles` to run repeated cycles until a wall-clock time budget elapses (for example `--duration 5m`). `--duration` and `--cycles` cannot be used together.

In duration mode, the session stops starting new cycles once the wall-clock budget elapses. A cycle that has already started completes fully even if the duration expires mid-cycle — the tool does not cut off requests in the middle of a cycle.

Use `--warmup` (or `"warmup"` in a config file) to send traffic for a separate duration before the measured session begins. Warm-up uses the same load mode, rate, headers, and timeouts as the measured session, and stops at a cycle boundary once its time budget elapses. Warm-up totals are printed separately and appear in the JSON report; they do not affect exit code, latency stats, or measured-session outcomes. `--dry-run` validates warm-up settings but sends no warm-up traffic. Cancelling during warm-up ends the run with exit code `2` and does not start the measured session.

### `gentle-pacing` (default)

The first request in a session starts immediately. Each subsequent request waits until `--interval` has elapsed since the previous request **started**. If a request takes longer than the interval, the next request starts as soon as the slow one finishes. Only one request is in flight at a time.

For example, `--requests 10 --interval 1s --cycles 1` sends 10 requests with about one second between each start (when responses are fast).

So `--requests 10 --interval 1s --cycles 60` sends 600 requests with about one second between consecutive starts (roughly 10 minutes of pacing when responses are fast).

Use `--cycle-interval` to pause between cycles instead of running back-to-back. For example, `--requests 10 --interval 1s --cycles 5 --cycle-interval 30s` sends five bursts of 10 requests (about 10 seconds each), with a 30-second rest between bursts.

### `fixed-rate`

Each request starts every `--interval` on a fixed session timeline (`0s`, `interval`, `2 × interval`, …), even if earlier requests are still running. Multiple requests may be in flight at once.

For example, `--load fixed-rate --requests 10 --interval 1s --cycles 1` starts one request per second for 10 seconds regardless of response time. Scheduling uses the session timeline (`phaseStart + (k - 1) × interval` per phase); if a timer fires late, the next wait shortens so the configured rate is preserved. Requests that are already late when their slot arrives start immediately without shifting later slots.

Per-cycle summaries (or `--progress` lines when enabled) are written as soon as each cycle finishes, in cycle order, while later cycles continue to be scheduled — in fixed-rate, gentle-pacing, and batch modes.

With `--verbose failures` or `--verbose full`, per-request output includes a session-wide `(index/total)` prefix on the header line.

When using `--load fixed-rate` with `--duration`, a bounded number of HTTP requests can be in flight at once (roughly how many intervals fit into typical response latency). Very slow responses can still leave many outstanding requests; prefer `gentle-pacing` or `batch` for long duration-based soaks when you need strictly limited concurrency, or use a longer interval in fixed-rate mode.

### `batch`

Sends up to `--batch` requests in parallel per **wave** within each cycle. Use `--load batch` when `--batch` is greater than 1. `--interval` is the minimum delay between **wave starts** (not individual request starts). A value of `0s` is allowed in batch mode for back-to-back waves.

`--batch` must not exceed `--requests`. If there are more requests in a cycle than `--batch`, the remainder is sent in a final partial wave (for example, `--requests 12 --batch 5` sends waves of 5, 5, and 2).

For example, `--load batch --requests 100 --batch 20 --interval 500ms --cycles 1` sends 100 requests in five waves of 20, with 500ms between wave starts.

## Payload file

The payload file must contain valid JSON. There are two formats:

### Single body (default)

Any JSON value — object, array, or primitive — is sent unchanged on every request. Example `payload.json`:

```json
{
  "orderId": 12345,
  "quantity": 2
}
```

Root-level arrays are also sent as a single body:

```json
[1, 2, 3]
```

### Multi-payload envelope

To rotate through multiple request bodies within each cycle, use a root object with **only** a `payloads` array. Example `payloads.json`:

```json
{
  "payloads": [
    {"orderId": 1, "quantity": 1},
    {"orderId": 2, "quantity": 3},
    {"orderId": 3, "quantity": 5}
  ]
}
```

Each array element is sent as the request body for one request, in order. If there are more requests in a cycle than payloads, the tool wraps back to the first item. Each new cycle starts again from the first payload.

Objects that include a `payloads` field alongside other fields (for example `{"orderId": 1, "payloads": [1, 2]}`) are **not** treated as an envelope — the full file is sent as a single body.

Pass the file path with `--payload`:

```powershell
--payload ./payload.json
```

For body-bearing methods (`POST`, `PUT`, `PATCH`), the selected payload is sent as the request body. For other methods, the payload file is still required and validated, but no body is attached.

### Templating

Payload bodies, the URL, header values (`--header`, `--headers`, and config `headers`), and the `--auth` value support two placeholder syntaxes:

| Syntax | When resolved | Examples |
|--------|----------------|----------|
| `${NAME}` | Once at startup from the process environment | `${TOKEN}`, `${BASE_URL}` |
| `{{name}}` | On every request (including warm-up) | `{{uuid}}`, `{{sessionIndex}}` |

Built-in placeholders:

- `{{uuid}}` — new random UUID per request
- `{{sessionIndex}}` — 1-based request index across the phase
- `{{cycle}}` — cycle number
- `{{request}}` — request number within the cycle
- `{{timestamp}}` — UTC request start time in ISO 8601 with a `Z` suffix

Escapes: `$${` emits a literal `${`, and `{{{{` emits a literal `{{`. An unterminated `${…` or `{{…` is kept as literal text.

In JSON bodies, substituted values are JSON-escaped (quotes, backslashes, control characters) without adding extra surrounding quotes, so both `"token": "${TOKEN}"` and `"amount": ${AMOUNT}` remain valid JSON. After environment substitution, each payload variant must still be valid JSON.

Built-in `{{name}}` placeholders must sit inside JSON strings in the payload file (for example `"sessionIndex": "{{sessionIndex}}"`). Unquoted built-ins are not substituted at load time and are rejected as invalid JSON.

A referenced environment variable that is not set, or an unknown built-in name, is a validation error that names the variable or built-in. The process exits with code `1` and sends no requests; `--dry-run` reports the same error. Startup summary and `--dry-run` plan show the URL and options as configured (placeholders unresolved). JSON reports include the configured URL with placeholders still unresolved, but userinfo and query values are masked so credentials and secrets in the URL do not appear in the file. The dry-run plan lists referenced environment variable names and built-ins used, never their values. `--verbose` output prints the actual request body after substitution.

Payload file paths, report paths, and headers file paths are not templated.

## Example

```powershell
dotnet run --project src/Stressor.App -- `
  --url https://api.example.com/orders `
  --payload ./payload.json `
  --method POST `
  --requests 10 `
  --interval 1s `
  --cycles 60
```

This sends 600 POST requests to the orders endpoint at a rate of 10 per second for about one minute.

### Fixed-rate load

```powershell
dotnet run --project src/Stressor.App -- `
  --url https://api.example.com/orders `
  --payload ./payload.json `
  --method POST `
  --requests 10 `
  --interval 1s `
  --cycles 60 `
  --load fixed-rate `
  --verbose failures
```

This starts one request per second for 600 seconds regardless of how long responses take. Use `--verbose failures` to print detail only when a request fails or is cancelled.

### Batch load

```powershell
dotnet run --project src/Stressor.App -- `
  --url https://api.example.com/orders `
  --payload ./payload.json `
  --method POST `
  --requests 100 `
  --batch 20 `
  --interval 500ms `
  --cycles 3 `
  --load batch `
  --verbose failures
```

This sends 300 requests in waves of 20, with 500ms between wave starts.

### Smoke test with full verbose

```powershell
dotnet run --project src/Stressor.App -- `
  --url https://api.example.com/orders `
  --payload ./payload.json `
  --method POST `
  --requests 1 `
  --interval 1s `
  --cycles 1 `
  --verbose full
```

Use `--verbose full` for short runs where you want request body, response body, and HTTP status on every request.

### Cycle rest between bursts

```powershell
dotnet run --project src/Stressor.App -- `
  --url https://api.example.com/orders `
  --payload ./payload.json `
  --method POST `
  --requests 10 `
  --interval 1s `
  --cycles 5 `
  --cycle-interval 30s
```

This sends five bursts of 10 requests with a 30-second pause between each burst.

### Authenticated endpoint

```powershell
dotnet run --project src/Stressor.App -- `
  --url https://api.example.com/orders `
  --payload ./payload.json `
  --auth 'Bearer ${API_TOKEN}' `
  --method POST `
  --requests 10 `
  --interval 1s `
  --cycles 60
```

## Output

While running, the tool prints a summary at the start, a line per cycle, and a final session report:

```
Stress test starting
  URL:      https://api.example.com/orders
  Method:   POST
  Auth:     configured
  Rate:     10 requests/cycle, 1s between starts
  Load:     gentle-pacing
  Timeout:  100s
  Cycle gap: 30s
  Cycles:   5 (50 total requests)

Cycle 1/5  OK 10  Fail 0  Avg 45ms  2.0 req/s
...
Session complete
  Succeeded: 598
  Failed:    2
  Latency:   min 32ms  avg 47ms  max 210ms  p50 45ms  p95 180ms  p99 205ms
  Throughput: 1.7 req/s
```

- **OK** — requests that matched the expected HTTP status (default: any 2xx)
- **Fail** — requests that returned an error status or could not complete
- **Avg** — average response time for successful requests in that cycle
- **req/s** / **waves/s** — completed requests (or batch waves) per second for that cycle, the session so far (`--progress`), or the full measured session (final summary and JSON report). Warm-up traffic and warm-up time are excluded; cancelled requests are excluded from the rate but count as failures. Shows `N/A` when elapsed time is zero.
- **Auth: configured** — shown when `--auth` was provided (the token itself is not printed)

### Progress output

Use `--progress` on long cycle-limited or duration-limited runs to print session-wide status after each cycle instead of per-cycle summaries:

```
[10/600]  OK 10  Fail 0  5.0 req/s
[20/600]  OK 20  Fail 0  4.0 req/s
```

For duration-limited soaks:

```
[1m00s/5m00s]  cycle 6  OK 60  Fail 0  1.0 req/s
```

`--progress` is ignored when `--verbose` is active (verbose per-request output would interleave with progress lines).

### Dry-run output

Use `--dry-run` to validate a scenario before sending traffic. The tool parses merged options, reads and validates the payload file, prints the resolved session plan, and exits without HTTP requests or JSON report output:

```
Dry run — no requests will be sent

  URL:      https://api.example.com/health
  Method:   POST
  Payload:  ./ok.json (1 body)
  Rate:     10 requests/cycle, 1s between starts
  Load:     gentle-pacing
  ...
  Cycles:   60 (600 total requests)

Validation passed.
```

If `--report` is set, the dry-run output notes that report writing is skipped.

### Verbose output

Use `--verbose failures` for stress runs: per-request detail is printed only when a request fails or is cancelled. Use `--verbose full` for short smoke/debug runs where every request is printed.

Each verbose block includes session index, cycle/request position, payload variant (`payload N/M`), request and response bodies (truncated at 1024 characters), and an outcome line with HTTP status.

At session end, when verbose is active and any requests failed or were cancelled, a compact failure digest is appended:

```
Failures (2):
  (12/600) HTTP 503 payload 3/8 120ms
  (47/600) timeout payload 1/8 80ms
```

## Stopping early

Press **Ctrl+C** to stop the session. The tool stops scheduling new requests or waves, waits for already-started work to finish, prints a partial report, and exits. With `fixed-rate` or `batch`, multiple requests may still be in flight when you cancel.

## Exit codes

| Code | Meaning |
|------|---------|
| `0` | All requests completed successfully |
| `1` | One or more requests failed, or the command-line arguments were invalid |
| `2` | The session was cancelled (for example, via Ctrl+C) |
