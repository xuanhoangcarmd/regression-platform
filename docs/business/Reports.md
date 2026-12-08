# Purpose

Generate business reports.

---

# Report Types

- Run Summary
- Compare Summary
- API Change Report
- Regression Trend Report

---

# Export Formats

- Excel
- PDF
- CSV

# Send Mail

From a report's detail page, **Send Mail** emails the report to the team through the server's SMTP
(the `Email` configuration section; the button explains when delivery is not configured).

- **Templates** — the sender picks one of the fixed templates: *Standard report*, *Executive brief*,
  *Detailed (per API)* or *Release sign-off*. A template fills the subject and the message with the
  fixed sections — greeting, the compared builds (run titles, environment, sprint, description),
  the compare result (score, risk level, counts, breaking APIs), a summary (the stored AI summary when
  one exists, else a factual one), the Compare and Report links, and the signature. Both the subject
  and the message stay editable; *Reset to template* restores them.
- **Recipients** — separate **To** and **Cc** lists (chips; pasted lists are split; invalid addresses
  are rejected), pre-filled with the default lists configured on the server (`Email:DefaultTo` /
  `Email:DefaultCc`); the sender's additions are remembered per project in the browser, and *Reset to
  default lists* restores the configured ones.
- **Attachment** — optionally attach the exported report file, choosing the format and options exactly
  as in **Export** (PDF, Excel, Test Results, Live Data Result, JSON); PDF / Excel / JSON can be zipped.
  The file is generated when sending; the server enforces the attachment cap (`Email:MaxAttachmentMb`).
- The email is sent as text + HTML (links clickable). Nothing is persisted; the page shows a short
  confirmation with the recipient count.
