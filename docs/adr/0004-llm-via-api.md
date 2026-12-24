# ADR-0004: Use an external LLM API behind a provider interface

- **Status:** Accepted, refined by [ADR-0024](0024-daimon-agent-design.md)
- **Date:** 2026-12-11

## Context

Neither machine has a usable GPU. Small local models run slowly on CPU and are weaker at tool use.

## Decision

Call an external LLM API through an internal provider interface. Local models (Ollama) remain optional for simple tasks.

## Consequences

Better agent quality at low cost for a single user, with a spending limit. The provider can be swapped without touching the domain.
