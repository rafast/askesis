# ADR-0022: Local backups of the whole virtual machine

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

ADR-0021 decided on a nightly backup encrypted by restic and stored outside the house, with an automatic restore test every month and one more backup before each migration. The object storage service chosen for it needs a credit card. Askesis is a portfolio project with one user and about 11 MB of data, most of which Garmin can send again. That plan costs more to build and to watch than the data is worth.

The server has a second disk, separate from the one that holds the virtual machines, and Proxmox VE already knows how to copy a running virtual machine.

## Decision

- **Proxmox copies the whole k3s virtual machine every night to the second disk of the same server**, and keeps the last 7 copies. The database goes with it.
- **The backup belongs to the `homelab` repository**, with the rest of the platform. The manifests here have none.
- **A restore is tested by hand** before real data enters production, and again when the way backups are made changes. There is no automatic monthly test.
- **There is no extra backup before the migrations.** Each migration runs in a transaction, so one that fails leaves the database as it was. For one that succeeds and is wrong, the way back is the copy from the night before.
- **These copies are not encrypted**, like the disk they come from. The developer accepts the risk for their own data.
- **A copy outside the house is required before any other person's data enters Askesis**, together with the disk encryption of ADR-0021.

This replaces the backup decisions of ADR-0021, the restic encryption in ADR-0014 and the condition on encrypted backups in ADR-0019.

## Consequences

- Nothing runs in the cluster for backups: no job, no key and no account.
- **A fire, a theft or a power surge can take the server and its backups together.** Wearable data can then be read again from Garmin. Check-ins, readiness history and conversations are lost.
- Whoever takes the disks can read the data on them.
- A restore brings back the whole virtual machine as it was that night, not only the database. Everything else in it is described in Git.
- At worst, one day of check-ins is lost, as before.
- Data that the user erases (ADR-0014) leaves the backups after 7 days.
