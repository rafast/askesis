# ADR-0016: Dokploy on the iMac for auxiliary services

- **Status:** Superseded by [ADR-0021](0021-production-platform.md)
- **Date:** 2026-12-21

## Context

Askesis is deployed with k3s and GitOps (ADR-0006). That path is part of the project's showcase: manifests in Git, images built in hosted CI, signature checks before deploy. The homelab also needs small services that are not part of Askesis's delivery path, such as an uptime check from outside the production cluster and a public status page (the mitigation planned in ADR-0002), plus personal tools and experiments.

Running those through GitOps would add manifests and pipelines for little value. A self-hosted deployment panel such as Dokploy or Coolify handles them in minutes, but their default flow (webhook, build on the server, preview deployments) conflicts with ADR-0005 and ADR-0006 if used for Askesis itself.

## Decision

- **Askesis** (staging and production) is deployed **only through k3s and GitOps**. This includes Prometheus, Grafana and Loki, which stay as code because they are part of the showcase.
- **Dokploy** runs on the **iMac** (ADR-0003) for auxiliary services: Uptime Kuma with the public status page, and personal tools that do not need GitOps.
- Each Dokploy service is described by a `compose.yml` kept in version control.
- The Dokploy panel is reachable **only through Tailscale**, never through Cloudflare Tunnel. It has full control of the iMac's Docker, so nothing deploys to it automatically from the public repository.
- The iMac is set up **at the end of the roadmap**, after production runs on the Ryzen. Until then, staging and auxiliary services wait.

### Why Dokploy and not Coolify

- Dokploy is built around Docker Compose, so each service stays close to infrastructure as code even outside k3s.
- It is simpler, which fits a handful of support services.
- Coolify's strengths, a large one-click catalog and multi-server management over SSH, do not matter for this use.

## Consequences

- Auxiliary services are cheap to add without diluting the GitOps showcase.
- The uptime check runs on a different machine from production, so it still alerts when the Ryzen is down.
- The iMac runs two ingress controllers: the Traefik of the staging k3s and the Traefik of Dokploy. One of them moves off ports 80 and 443, which is easy because exposure is through Cloudflare Tunnel and Tailscale.
- 12 GB of RAM is shared by the staging k3s, the monitoring stack and Dokploy. Memory is measured after setup.
- Dokploy is one more panel with high privileges to keep updated and private.
