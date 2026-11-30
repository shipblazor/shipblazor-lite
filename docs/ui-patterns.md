# Notifications, confirmations and the sidebar

Three small patterns used across the app, built in (no extra library), styled to match, and working in dark mode,
right-to-left and on phones.

## Pop-up notifications

Add `data-toast` to a message and it pops up in the corner instead of sitting in the page:

```razor
@if (saved)
{
    <div data-toast class="alert alert-success" role="alert">@L["Invoice saved."]</div>
}
```

The colour and icon follow the alert class: `alert-success`, `alert-danger` (error), `alert-warning` or `alert-info`.
Successes disappear after a few seconds (hovering pauses them); errors and warnings stay until closed. Links inside
the message keep working. Without JavaScript the message simply stays in the page, so nothing is lost.

From your own script: `toast("success", "Copied")`.

Keep information people must act on in the page instead: security warnings, a link someone must copy, anything that blocks the next step.

## Confirmations

Add `data-confirm` to a form, or to one submit button, and people are asked first:

```razor
<form method="post" @onsubmit="() => DeleteAsync(invoice.Id)" @formname="@($"delete-{invoice.Id}")"
      data-confirm="@L["Delete invoice {0}?", invoice.Number]"
      data-confirm-text="@L["This can't be undone."]"
      data-confirm-ok="@L["Delete"]"
      data-confirm-kind="danger">
```

`data-confirm-kind="danger"` gives the red style and puts the keyboard focus on *Cancel*, so pressing Enter by
accident is safe. Escape and clicking outside also cancel. Deleting, removing, revoking, leaving, transferring
ownership, new secrets and support sign-ins all ask first.

## Sidebar

The *Collapse menu* button at the bottom of the sidebar (or **Ctrl+B** / **⌘B**) switches between the full menu
and an icon rail; hovering an icon shows its name. The choice is remembered in a cookie and rendered by the server,
so the page never jumps on load. Phones keep the slide-in menu. To add a link, follow the pattern in
`Components/Layout/NavMenu.razor`: an `<Icon>` followed by `<span class="side-label">`.
