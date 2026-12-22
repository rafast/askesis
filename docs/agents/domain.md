# Domain docs

How agents and engineering skills use this repository's domain documentation. The repository has a single context: one glossary and one ADR folder.

## Before exploring, read these

- [`GLOSSARY.md`](../../GLOSSARY.md) at the repository root.
- The ADRs in [`docs/adr/`](../adr/) that touch the area you are about to work in.

## Use the glossary's vocabulary

When your output names a domain concept (an issue title, a class, a test name, a proposal), use the term as the glossary defines it, such as *readiness category*, *local day* or *check-in*.

A concept missing from the glossary is a signal: either the project does not use that language, or there is a real gap. For a real gap, add the term to the glossary in the same pull request.

## Raise ADR conflicts

When your output contradicts an ADR, say so explicitly instead of overriding it:

> _Contradicts ADR-0013 (module boundaries), but worth reopening because…_

A decision changes through a new ADR that supersedes the old one. Accepted ADRs keep their text; at most they get a status note pointing to the ADR that refines them.
