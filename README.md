# Secure Banking System

[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A C# web application for simulating banking with fictional funds.

## Table of Contents

- [Overview](#overview)
- [Features](#features)
- [Installation](#installation)
- [Usage](#usage)
- [API Reference](#api-reference)
- [Configuration](#configuration)
- [Contributing](#contributing)
- [License](#license)

## Overview

Secure Banking System uses ASP.NET Core for the backend, SQLite for persistence, and plain HTML, CSS, and JavaScript for the browser interface. Signed-in users can open demo accounts, deposit and withdraw fictional US dollars, and review their balances and recent activity. Each deposit or withdrawal updates the balance and its activity record in the same database transaction.

## Features

- Email and password registration, sign-in, and sign-out.
- Demo USD accounts with balances and a recent activity list.
- Deposits and withdrawals with amount validation and an insufficient-funds check.
- ASP.NET Core Identity password hashing, HTTPS session cookies, and temporary lockout after repeated failed sign-in attempts.
- Antiforgery tokens on authentication forms.
- SQLite persistence with EF Core migrations applied at startup.
- Integration tests for authentication, account ownership, and balance changes, with a Release build and test run in GitHub Actions.

## Installation

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Run `dotnet --list-sdks` to check your installation.
- Git to clone the repository.

### Quick Start

Run these commands in PowerShell. If you already have the repository, start with `dotnet restore` from its root.

```powershell
git clone https://github.com/wdopen-nk/secure-banking-system.git
Set-Location secure-banking-system
dotnet restore SecureBanking.sln
dotnet dev-certs https --trust
dotnet run --project src/SecureBanking.Web --no-launch-profile --urls https://localhost:7128
```

## Usage

Open [https://localhost:7128](https://localhost:7128). Register with a fictional address such as `demo@example.test` and a demo password, then sign in from the home page.

On the account page, choose **Create demo account**. Select an account, enter a demo amount such as `25.50`, and choose **Deposit** or **Withdraw**. The page shows the current balance and the 10 most recent transactions.

## API Reference

### Authentication

The authentication API uses cookies over HTTPS.

| Endpoint | Purpose |
| --- | --- |
| `GET /api/auth/csrf` | Returns a `requestToken` and sets the matching cookie. |
| `POST /api/auth/register` | Creates a user from an email and password. Returns `204` on success. |
| `POST /api/auth/sign-in` | Verifies credentials and sets the session cookie. Returns `204` on success or `401` for invalid credentials. |
| `GET /api/auth/session` | Returns the signed-in user's email as JSON or `401` for guests. |
| `POST /api/auth/sign-out` | Clears the current session cookie. Returns `204` on success. |

Registration and sign-in accept JSON such as `{"email":"demo@example.test","password":"Demo-only_9781"}`. Keep the cookies and send the token from `GET /api/auth/csrf` in the `X-CSRF-TOKEN` header with every POST. Fetch a fresh token after signing in or out.

### Bank accounts

These endpoints require a signed-in session. Send the same antiforgery header on account POSTs.

| Endpoint | Purpose |
| --- | --- |
| `GET /api/accounts` | Lists accounts owned by the signed-in user. |
| `POST /api/accounts` | Creates a demo USD account with a zero balance. Returns `201` with its ID and account number. |
| `GET /api/accounts/{id}` | Returns the account balance and up to 10 recent transactions. |
| `POST /api/accounts/{id}/deposits` | Deposits a positive amount and returns `204` on success. |
| `POST /api/accounts/{id}/withdrawals` | Withdraws a positive amount and returns `204` on success. |

Use the returned `id` in URLs. A deposit or withdrawal accepts a JSON string amount, for example `{"amount":"25.50"}`. Use a dot and up to two decimal places. Responses also use strings for money values. Invalid amounts return `400`. Insufficient funds or a balance limit returns `409`. Missing accounts and accounts owned by other users return `404`.

## Configuration

The SQLite database defaults to `src/SecureBanking.Web/secure-banking.db`. To use another location, set `ConnectionStrings__Banking` to an SQLite connection string such as `Data Source=C:\data\secure-banking.db` before starting the app. Keep the database outside the `public` directory.

To apply migrations separately, run `dotnet tool restore` and then `dotnet ef database update --project src/SecureBanking.Web`.

## Contributing

Run the integration tests from the repository root before opening a pull request.

```powershell
dotnet test SecureBanking.sln
```

## License

This project uses the [MIT License](LICENSE).

