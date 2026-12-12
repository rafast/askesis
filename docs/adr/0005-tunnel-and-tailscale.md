# ADR-0005: Expose with Cloudflare Tunnel, administer with Tailscale

- **Status:** Accepted
- **Date:** 2026-12-11

## Context

Home internet in Brazil often sits behind CGNAT, and open router ports increase the attack surface.

## Decision

Use Cloudflare Tunnel for the public demo and Tailscale for administration. SSH is key-only and never exposed to the internet.

## Consequences

No inbound ports open. Adds a dependency on Cloudflare and Tailscale.
