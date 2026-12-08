# Secure Banking System

Secure Banking System is a C# and ASP.NET Core web application for simulating banking with fictional funds.

## What is implemented

The application serves a plain HTML and CSS home page over HTTPS. An integration test verifies that the page and its stylesheet load, and GitHub Actions builds and tests the solution on pushes and pull requests.

## Prerequisites

- Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Run `dotnet --list-sdks` to check your installation.

## Run locally

From the repository root, restore, build, and test the solution:

```powershell
dotnet restore SecureBanking.sln
dotnet build SecureBanking.sln --no-restore
dotnet test SecureBanking.sln --no-build
```

Trust the local HTTPS development certificate once, then start the application:

```powershell
dotnet dev-certs https --trust
dotnet run --project src/SecureBanking.Web
```

Open [https://localhost:7128](https://localhost:7128) in your browser.

## Project layout

| Path | Purpose |
| --- | --- |
| `SecureBanking.sln` | Solution file for the web and test projects. |
| `src/SecureBanking.Web` | ASP.NET Core host. It serves the home page and stylesheet from `wwwroot`. |
| `tests/SecureBanking.Tests` | xUnit integration tests that start the app in memory and make HTTP requests. |
| `.github/workflows/dotnet-ci.yml` | GitHub Actions workflow for restoring, building, and testing the solution. |

The web project uses `appsettings.json` for logging and allowed hosts, and `Properties/launchSettings.json` for the local HTTPS address.

