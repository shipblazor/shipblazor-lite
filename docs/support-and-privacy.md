# Activity log and privacy

## Activity log

Owners and admins see **Activity** (`/app/activity`): who did what, newest first. Recorded actions include
creating and renaming the organization, invitations, joins, leaving and removals, ownership transfers, projects
and data exports.

Record your own actions with `AuditLog.RecordAsync(organizationId, action, target)`, and add a sentence for the
action in `Features/Audit/AuditText.razor`.

## Data export and account deletion (GDPR)

- **Export:** owners and admins can download everything stored for an organization as JSON from
  **Settings → Export data**: the organization, members, projects and activity.
- **Personal data:** under *Account → Personal data*, people can download their own data (built into Identity).
- **Delete account:** people can delete their account. Organizations where they are the only member are deleted
  with them. If they own an organization other people use, deletion is blocked until they make someone else the
  owner (on the Members page) or delete the organization.
- **Delete organization:** owners can delete an organization from Settings after typing its name.

Update `Terms.razor` and `Privacy.razor` with your company details and any data you add.
