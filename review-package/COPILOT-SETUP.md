# GitHub Copilot Coding Agent — Setup

Status: PENDING OWNER ENABLEMENT. Copilot is not considered connected until an assigned test/review issue produces a documented response or draft PR.

## Scope
- Repository: `muhameedshawky9-hash/Idle-Farm-Empire`
- Review branch: `review/gameplay-animal-audit`
- Review files: `review-package/source/`
- Do not merge the review branch into `main`.
- Do not modify Gameplay or animal systems before review and an approved development plan.

## Permissions
- No Admin permission.
- No passwords or Personal Access Tokens are shared.
- Copilot works through the owner's GitHub Copilot plan and repository access controls.
- The person assigning work needs a paid Copilot plan that includes the coding/cloud agent and write access to the repository.
- Keep `main` protected: require a pull request and human review before merge; do not allow Copilot to merge.
- Review any Actions/workflow runs and approve only the runs required for the assigned task.

## Owner steps
1. Open GitHub account Copilot feature settings and confirm Copilot coding/cloud agent is enabled for the account.
2. Open the repository and confirm Copilot appears under an issue's **Assignees** list.
3. Create a review-only issue that points to `review-package/REVIEW_INDEX.md` and `review-package/source/`, explicitly prohibiting code changes and merge to `main`.
4. Assign the issue to **Copilot**, selecting `review/gameplay-animal-audit` as the base branch if GitHub offers a base-branch choice.
5. Verify Copilot acknowledges the issue and returns a documented review or draft PR. Record the issue/PR link and PASS/FAIL in `communication/REPORTS.md`.
6. If Copilot does not appear, check the paid plan and account feature setting; do not create or share a token as a workaround.
