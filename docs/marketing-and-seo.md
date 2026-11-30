# Marketing site and SEO

## Pages

| Page | File |
|---|---|
| Landing `/` | `Components/Pages/Home.razor` (features and FAQ are lists at the bottom) |
| Blog `/blog`, `/blog/{slug}` | `Features/Marketing/Pages/BlogIndex.razor`, `BlogPostPage.razor` |
| Terms `/terms`, Privacy `/privacy` | `Features/Marketing/Pages/Terms.razor`, `Privacy.razor` (**placeholders: replace before launch**) |

Public pages use `Components/Layout/MarketingLayout.razor` (top bar and footer). The signed-in app uses `MainLayout`.
To add a page, create a `.razor` file with `@layout MarketingLayout`, add `<Seo Title="..." Description="..." />`,
and add its path to `StaticPages` in `Features/Marketing/SeoEndpoints.cs` so it's in the sitemap.

## Branding

- `Site` settings: name, tagline, description, support email, company name, `BaseUrl`.
- **Colors:** change `--brand` (plus `--brand-hover`, `--brand-tint`, `--brand-ink`) at the top of `wwwroot/app.css`. The whole app, sign-in pages and marketing site follow it. The UI is built on Bootstrap 5 with a small design system on top (panels, rows, meters, pills, avatars).
- **Font:** Instrument Sans, bundled in `wwwroot/fonts` (no external font service). To change it, replace the files and `--font`.
- **Icons:** `Components/Ui/Icon.razor` holds a set of [Lucide](https://lucide.dev) icons; add more by copying an icon's SVG paths.
- Social sharing image: replace `wwwroot/og-image.png` (1200×630).
- Favicon: `wwwroot/favicon.png`.

## Blog

Add a Markdown file to `Content/blog`. The file name is the URL: `Content/blog/launch-day.md` → `/blog/launch-day`.

```markdown
---
title: Launch day
description: One sentence for search results and social cards
date: 2026-12-01
author: Jane Doe
tags: news, launch
draft: false
---

Your post. **Markdown**, tables, code blocks and quotes all work.
```

In Development, edits show on refresh. In production, posts are read once at startup (redeploy to publish).

## SEO included

- `<Seo>` component: title, meta description, canonical URL, Open Graph and Twitter cards, optional `noindex`
  and schema.org JSON-LD (`SoftwareApplication` on the landing page, `BlogPosting` on posts).
- `/sitemap.xml` with all public pages and posts; `/robots.txt` that hides the app, admin and account pages.
- Pages are rendered on the server, so search engines see full content.
- Missing blog posts return a real 404.

After deploying, submit `https://yourdomain.com/sitemap.xml` in Google Search Console.
