# Murmur: message app POC

[![CI](https://github.com/mmarchesotti/message-app-poc/actions/workflows/ci.yml/badge.svg)](https://github.com/mmarchesotti/message-app-poc/actions/workflows/ci.yml)

Real-time 1-1 chat with ASP.NET Core MVC (.NET 10), SignalR, jQuery and MongoDB.

> **Not for public deployment.** Signing in only takes a name, so anyone can sign in as anyone.

## Run

Needs the .NET 10 SDK and Docker.

```sh
docker compose up -d --wait
dotnet run --project src/MessageApp.Web
```

Open http://localhost:5080. To chat with yourself, sign in with another name in a private window.

### On a tailnet

```sh
docker compose --profile app up -d --build --wait
tailscale serve --bg --https=10443 http://127.0.0.1:5081   # stop: tailscale serve --https=10443 off
```

The app then runs in a container that restarts with Docker, at `https://<machine>.<tailnet>.ts.net:10443`.
Everyone on the tailnet can sign in under any name. Never use `tailscale funnel`, which is public.

## Test

```sh
dotnet test                                        # everything
dotnet test --project tests/MessageApp.UnitTests   # fast, no Docker
dotnet test --coverage
```

The integration tests start their own MongoDB with Testcontainers, so Docker must be running.
Tests use xUnit v3 on Microsoft.Testing.Platform, are named `Method_Scenario_Expectation` and
follow Arrange-Act-Assert. The browser code has no automated tests.

## Features

- Conversations ordered by latest message, with preview, time, unread badge and bold unread rows
- Sent, delivered and read ticks; a message counts as read only once it is on screen
- Typing indicator, online and last seen
- Contacts by name, including people who have not signed in yet
- Offline sending with automatic retry and no duplicates, drafts, delete for everyone
- Search, emoji, older messages on scroll, dark theme, mobile layout

## Structure

| Project | Role |
| --- | --- |
| `src/MessageApp.Core` | Domain, rules and repository interfaces; no dependencies |
| `src/MessageApp.Infrastructure` | MongoDB repositories and indexes |
| `src/MessageApp.Web` | MVC pages, JSON API, SignalR hub and the jQuery client |
| `tests/MessageApp.UnitTests` | Services and rules, with NSubstitute and a fake clock |
| `tests/MessageApp.IntegrationTests` | Repositories, HTTP and WebSockets against a real MongoDB |

## Limits

Presence lives in memory and SignalR has no backplane, so run a single server. There are no groups,
media, calls or encryption.
