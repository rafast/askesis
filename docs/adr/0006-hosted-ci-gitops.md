# ADR-0006: Hosted CI runners and pull-based GitOps deployment

- **Status:** Accepted, refined by [ADR-0021](0021-production-platform.md)
- **Date:** 2026-12-11

## Context

A self-hosted GitHub runner attached to a public repository can execute code from untrusted pull requests on the server.

## Decision

CI runs on GitHub-hosted runners. The server pulls signed images through GitOps (ArgoCD or Flux).

## Consequences

The server never runs untrusted CI code. Deployments are declarative and auditable.
