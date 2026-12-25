# Issue tracker: Linear

Work for this repository is tracked in Linear, team **Askesis** (key `ASK`). The GitHub integration links issues, branches and pull requests ([ADR-0010](../adr/0010-linear-github-integration.md)).

## Issues

- One issue per change, with a problem statement and what "done" means.
- Label it with the change type: **Feature**, **Improvement**, **Bug** or **Chore**.
- Statuses: Backlog, Todo, In Progress, In Review, Done, Canceled, Duplicate. The integration moves an issue to In Progress, In Review and Done as its branch and pull request progress.
- **Tech debt** marks something acceptable today and worth improving later. It says what it is, its impact and how to measure the improvement.
- An issue handed to an implementer agent follows the [card template](implementation-cards.md).
- There are no triage labels. New ideas go to Backlog; issues ready to work on go to Todo.

## Branches and pull requests

- The branch name is the issue's Linear branch name (`gitBranchName`), such as `ask-12-daily-check-in`. It links the branch to the issue.
- The pull request body keeps `Closes ASK-<n>`, so Linear closes the issue on merge.

## When a skill says "publish to the issue tracker"

Create a Linear issue in team `ASK` with a type label, through the Linear connector when it is available. Otherwise, give the developer the title and description to create it.

## When a skill says "fetch the relevant ticket"

Read the Linear issue by its identifier, such as `ASK-12`. The developer normally passes the identifier or the branch name.
