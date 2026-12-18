# GitHub Repository Operations

## Pull request and CI workflow

The team has used pull requests for the DevOps changes merged into `main` (including the deployment workflow and its fixes). The CI workflow runs formatting verification, Release build, automated tests, the Domain coverage threshold, and a Docker image build. The `PayLink CI/CD` workflow runs on pushes to `main`, publishes the tested image, exports it as a short-lived workflow artifact, and deploys it to the configured Windows self-hosted runner.

## Private-repository branch protection limitation

GitHub's current plan documentation states that protected branches are available on GitHub Free for **public** repositories, while protected branches in **private** repositories require GitHub Pro, GitHub Team, or GitHub Enterprise. The repository is intentionally private, so do not make it public merely to obtain this setting without explicit team approval.

Official references:

- https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches
- https://docs.github.com/en/get-started/learning-about-github/githubs-plans

If the team later enables a plan that supports branch protection for private repositories, configure `main` to require pull requests, at least one approving review, the `build-and-test` status check, conversation resolution, and no force pushes or branch deletion.

Until then, continue using pull requests and wait for the CI check before merging. This is a documented plan limitation, not proof that `main` is technically protected.
