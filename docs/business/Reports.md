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
- **Attachments** — up to 5 exported report files, each with its own format and options exactly as in
  **Export** (PDF, Excel, Test Results, Live Data Result, JSON) and its own "compress into a ZIP" choice;
  the modal opens with the PDF report plus a Test Results ZIP. The files are generated when sending; the
  server enforces the count and the total size cap (`Email:MaxAttachmentMb`).
- The message supports a light formatting (`## Heading`, `**bold**`, `• bullet`); **Preview** shows
  the email as recipients will see it — a branded HTML layout (title band with project + report id,
  section headings, bold labels, clickable links, footer), with a plain-text version alongside.
- The PDF attachment / export can include the compare's **change patterns** (the Compare page's AI
  Insights: change type, path, occurrences, requests, distinct transitions, old → new samples per API).
- Nothing is persisted; the page shows a short confirmation with the recipient count.
