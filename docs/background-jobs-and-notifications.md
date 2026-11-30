# Background jobs, email queue and notifications

## Email queue

Emails are not sent during the web request. They're saved to the `EmailQueue` table and sent by
`EmailDeliveryWorker`, which wakes up immediately when a new email is queued.

- A failed send is retried up to 6 times, waiting 2, 4, 8, 16 and 32 minutes between attempts.
- Emails survive restarts and deploys because the queue is in the database.
- When several app instances run, each email is claimed by one instance only.
- The admin overview shows emails waiting and emails that failed.

## Maintenance

`MaintenanceWorker` runs once a day:

- deletes invitations that expired more than 30 days ago, sent emails older than 30 days and read notifications
  older than 90 days

Add your own scheduled work in `Features/Jobs/BackgroundJobs.cs`. Both workers are ordinary
`BackgroundService` classes; no extra package is needed.

## In-app notifications

The bell in the sidebar shows unread notifications; the list is at `/app/notifications`. Built-in
notifications:

| When | Who is told |
|---|---|
| Someone joins an organization | Owners and admins |
| Someone leaves an organization | Owners and admins |
| Ownership is transferred to you | The new owner |

Send your own with `NotificationService.NotifyUserAsync` or `NotifyAdminsAsync`, then add the text for the new
kind in `Features/Notifications/NotificationText.razor`.
