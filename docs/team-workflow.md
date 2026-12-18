# Team Git workflow

## First-time setup

1. A repository owner invites every teammate as a collaborator if the repository is private.
2. A teammate clones the repository:
   ```powershell
   git clone https://github.com/YosefRageh/PayLink.git
   cd PayLink
   ```
3. The teammate starts Docker Desktop and runs:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\\start-paylink.ps1
   ```

Each developer has a private local `.env` and SQL Server volume. Do not copy another teammate's `.env` or database volume. The code, migrations, demo provider catalog, and startup process are shared through Git.

## Daily work

Do not develop directly on `main`. Create one branch per task:

```powershell
git switch main
git pull origin main
git switch -c feature/short-task-name
```

After making changes:

```powershell
git status
dotnet test PayLink/PayLink.slnx -c Release
git add .
git commit -m "Describe the change"
git push -u origin feature/short-task-name
```

Open a Pull Request into `main`. Wait for GitHub Actions to pass, review the diff, then merge. Small focused PRs reduce conflicts.

Before starting another task, update the local main branch and rebase/merge the latest main into the feature branch. Do not share one working branch among multiple people.

## Repository protection

In GitHub repository settings, protect `main`:
- Require a Pull Request before merging.
- Require the PayLink CI status check to pass.
- Require at least one teammate review when team size permits.
- Block force pushes and branch deletion on `main`.

These are GitHub repository settings; they cannot be applied by committing a source file.

## Secrets and data

- `.env` is local and ignored by Git.
- Every teammate creates their own Demo secrets and database volume.
- Do not send `.env` in a team chat or commit it.
- No actual provider tokens are required for the mock billers in this coursework build.
