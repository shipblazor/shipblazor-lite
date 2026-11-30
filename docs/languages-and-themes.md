# Languages, right-to-left and themes

## Languages

Lite ships in English, with the translation system already in place. Every piece of text in the UI is written
in English and wrapped like this:

```razor
<h1>@L["Projects"]</h1>
<p>@L["People who can access {0}.", current.Name]</p>
```

`L` is available in every component. To add a language:

1. Create `Content/i18n/de.json` (for German) with the English text as keys and your translations as values,
   keeping `{0}` placeholders: `{ "Projects": "Projekte" }`.
2. List it in `appsettings.json`: `"Localization": { "Cultures": [ "en", "de" ] }`.

A language menu appears as soon as there's more than one. A missing translation falls back to English, so
nothing breaks while you work. Dates and numbers follow the language automatically.

The app's styles use logical CSS properties (`margin-inline-start`, `inset-inline-end`...), so right-to-left
languages lay out correctly too.

> ShipBlazor Pro includes complete Arabic, French and Spanish translations, an Arabic font and full
> right-to-left support. See [shipblazor.github.io](https://shipblazor.github.io).

## Themes

Light, dark, or automatic (follows the device). People switch from the account menu, Preferences, or the moon/sun
button on public pages. The choice is saved in a `theme` cookie and applied before the page paints, so there's no flash.

The dark palette is the `[data-bs-theme="dark"]` block in `wwwroot/app.css`. Bootstrap components follow it too.
When you add styles, use the color variables (`var(--surface)`, `var(--ink)`, `var(--line)`...) rather than fixed colors,
and both themes will just work.
