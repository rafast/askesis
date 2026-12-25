# ADR-0029: Sign in without an administrator account or codes by email

- **Status:** Accepted
- **Date:** 2026-12-25

This ADR changes two points of [ADR-0026](0026-sign-in-with-pocket-id.md): the administrator account and the one-time code by email. The rest of it stays as decided there.

## Context

ADR-0026 was written before Pocket ID was installed. It planned a separate administrator account, and a one-time code by email for a user who loses the passkey. Installing it showed that neither is needed:

- Pocket ID reads its settings from environment variables, and has an API that accepts a key kept on the server. A script can create the user, the app and the API without anyone signing in as an administrator.
- The code by email needs a delivery service. It also lets whoever controls the mailbox sign in to an app with health data.
- There is one user, who also runs the server and reaches it through Tailscale.

## Options considered

| Option | Why not, or why |
| --- | --- |
| Administrator account and code by email, as in ADR-0026 | An account worth stealing and a mailbox that opens the app, both reachable from the internet. |
| A second passkey as the only way back | Worth having, but it does not help when both are lost. |
| **Settings in Git, a script, and a single-use link** | Changing anything requires the private network, which only the developer reaches. |

## Decision

- **No administrator account.** The settings of Pocket ID are in the `homelab` repository. A script there creates the user, the app and the API over the private network, with a key kept in the cluster.
- **No email.** Pocket ID stores no email address and sends no messages.
- **A lost passkey is replaced with a single-use link.** The same script creates it over the private network. It is valid for one hour.
- **The addresses are** `id.rafatelles.dev` for the sign-in and `askesis-api.rafatelles.dev` for the API. The passkey is tied to the first one, so it does not change.

The administration endpoints stay blocked at the tunnel, because the key of the script would also open them.

## Consequences

- No account can administer Pocket ID from the internet, and the user's mailbox gives no access to Askesis.
- No email delivery service has to be chosen, paid for or protected.
- Getting back in depends on reaching the cluster, at home or through Tailscale. When the server is down, nobody signs in, but the API is down too.
- Whoever holds the single-use link signs in as the user until it is used or expires. It is never sent in a message.
- The key in the cluster is now the most sensitive secret of the sign-in. It is encrypted in Git, and whoever administers the cluster can read it.
- A second user would need another way to recover access, because they cannot reach the private network. This decision is reviewed before that.
