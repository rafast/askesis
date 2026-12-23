# ADR-0021: Production platform

- **Status:** Accepted, refined by [ADR-0022](0022-local-backups.md)
- **Date:** 2026-12-22

## Context

The Ryzen already runs Proxmox VE, and a private repository, `homelab`, describes that server. Its plans and the ones in this repository contradict each other: what the iMac does, how many k3s nodes there are, which monitoring stack is used and who provisions the machines.

The server has 16 GB of RAM and one physical machine, and the iMac has 12 GB. Askesis has one user, who is also the developer, and about 11 MB of data after importing one year.

## Decision

### Who owns what

| Repository | Owns |
| --- | --- |
| `homelab` (private) | The platform: virtual machines, k3s, Argo CD, tunnel, monitoring and the secrets of this installation. |
| `askesis` (public) | The application: container image and Kubernetes manifests, including its database, migrations and backups. |

Askesis is one application on that platform. Its manifests hold no host names, secrets or anything else that belongs to one installation.

### Cluster

- Production runs on **one k3s virtual machine** of about 8 GB. Several nodes on the same physical machine would cost memory and still go down together.
- **Argo CD** applies the manifests. ADR-0006 left the choice between it and Flux open.
- Askesis is deployed **only through k3s and GitOps**.

### Database

- **PostgreSQL runs inside k3s**, from the official image, with its own volume. An operator such as CloudNativePG is too much for one small database.
- **Migrations run as a separate job before each new version**, with the same image. If the job fails, the version already running stays up.
- The database is backed up before the migrations run.
- The host connects with a role that reads and writes rows and **cannot change tables**. Only the migration job can.

### Releases

- Every merge to `main` builds, scans and signs an image. Nothing is deployed.
- **Production changes only when the release pull request is merged** (ADR-0009). Argo CD follows the release tags, so the manifests and the image change together.
- **There is no staging for now.** It is planned as a namespace in the same cluster, with its own database and synthetic data.

### Backups

- **One backup per night**, encrypted by restic before it leaves the server, to an object storage service outside the house.
- **A restore test runs every month**, automatically.
- Real data enters production only after a restore has worked.

### Encryption at rest

- **The server's disk is not encrypted for now.** Production holds only the developer's own data, and the developer accepts the risk.
- **Disk encryption is required before any other person's data enters Askesis.** This replaces the LUKS requirement of ADR-0014 and the condition in ADR-0019.
- Backups are always encrypted, because they leave the house.

### Secrets

- **Sealed Secrets** for what runs in the cluster, because it works with Argo CD without extensions. **SOPS** for what provisions the machines.
- Both live in the `homelab` repository. The master keys are kept in a password manager.

### Monitoring

- **VictoriaMetrics, Grafana and Loki**, on the server, after the first deployment. VictoriaMetrics replaces Prometheus because it uses less memory.
- An external service checks that Askesis is up, until the iMac takes over.

### The iMac

- It runs **Proxmox Backup Server, a second DNS server and Uptime Kuma**, and is set up at the end.
- **Dokploy leaves the plan.** With one auxiliary service left, a deployment panel is not worth keeping updated and private.
- This replaces ADR-0003 for the iMac, and ADR-0016.

## Consequences

- The server is described in one place, and the manifests here can be used in any cluster.
- **Production is the first place where a version runs on the server.** The integration tests against a real PostgreSQL, the backup before migrations and the restore test reduce this risk but do not remove it.
- The previous version runs while the migrations do, and it may have to stay. So each migration must keep the previous version working.
- When the server is down, so are its metrics and logs. Only the external check notices.
- At worst, one day of check-ins is lost. Wearable data can be read again from Garmin.
- Whoever takes the disk can read the data on it. Encrypting it later means moving the virtual machines.
- Data that the user erases (ADR-0014) stays in the backups until they expire.
