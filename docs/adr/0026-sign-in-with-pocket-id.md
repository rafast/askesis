# ADR-0026: Sign in with Pocket ID

- **Status:** Accepted, changed by [ADR-0029](0029-sign-in-without-an-administrator.md) (administrator account and code by email)
- **Date:** 2026-12-24

This ADR replaces Cloudflare Access in [ADR-0015](0015-api-contract-and-access.md) and refines [ADR-0005](0005-tunnel-and-tailscale.md). The private MCP server and the rule that only development can turn the validation off stay as decided in ADR-0015.

## Context

ADR-0015 puts Cloudflare Access in front of the API. Two things changed:

- Its free plan asks for payment details, and this stage should cost nothing. Cloudflare Tunnel does not depend on that plan: it needs a free account and a domain.
- The client is now a native app ([ADR-0025](0025-ios-app.md)). Access is designed around a browser that is redirected to a sign-in page.

## Options considered

| Option | Why not, or why |
| --- | --- |
| Sign-in in our own .NET code (ASP.NET Core Identity, OpenIddict) | We would own sessions, account recovery and token issuing, the parts where a mistake costs most. |
| Keycloak, authentik | Free, but heavy for one user on an 8 GB virtual machine. |
| Tailscale only | Real data never reaches the internet, but the VPN must always be on. |
| **Pocket ID** | Open source, small, a certified OpenID Connect provider and without passwords. |

## Decision

### Authentication

- **Pocket ID** runs in the k3s cluster and is the identity provider. It is part of the platform, so its manifests live in the `homelab` repository (ADR-0021).
- The user signs in with a **passkey** (Face ID). A **one-time code by email** is the fallback.
- The iOS app is a **public client**: authorization code flow with PKCE, in the system's sign-in sheet. Tokens are kept in the iOS Keychain. The app stays signed in while it is used at least once every 30 days.

### Authorization

- **Authorization stays in .NET.** The API validates the signature, issuer, audience and expiry of the token on every request, and then decides whether that user may access the data.
- An endpoint requires a valid token by default, as today. Outside development, the API refuses to start without the issuer and the audience.
- The demo is a separate instance without sign-in (ADR-0025).

### Exposure

- The API, the demo and the sign-in pages of Pocket ID are published through **Cloudflare Tunnel**. Everything else is reachable only through Tailscale.
- The administration endpoints of Pocket ID (`/api/admin/`) are **blocked at the tunnel**, and used only from the private network.
- Sign-up is closed: the administrator creates the users.
- The administrator is a separate account that signs in only with a passkey, never with a code by email.
- New versions of Pocket ID arrive as automatic pull requests in `homelab`.

### Order

The domain is chosen before Pocket ID is configured, because a passkey is tied to the address where it was created.

## Consequences

- No monthly cost, and no password is stored anywhere.
- The change in the API is small, because it already validates a signed JWT. The issuer, the audience and where the token arrives change.
- We now run an internet-facing identity service. Version 3 of Pocket ID was released in December 2026, and two high-severity flaws were fixed since August 2026. The closed administration and the quick updates reduce this risk, and do not remove it.
- Cloudflare no longer filters requests by identity before they reach the server, so the validation in the API is the only gate. Its tests must cover every endpoint.
- Whoever controls the user's email can sign in with a code, so that mailbox needs two-step verification.
- If Pocket ID is down, new sign-ins fail. An app with a valid token keeps working until the token expires.
- The one-time code needs an email delivery service, chosen when the sign-in is built.
- Pocket ID can also protect Grafana and Argo CD later.
