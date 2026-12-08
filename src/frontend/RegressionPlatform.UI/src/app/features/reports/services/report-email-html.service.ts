import { Injectable } from '@angular/core';

/**
 * Renders the message composed in the Send Mail modal into the HTML part of the email. The text keeps a
 * tiny markup: `## Heading` = a section title, `**Label:** value` lines = rows of a two-column facts
 * table (consecutive ones form one table), `• item` = a bullet, `**bold**` anywhere, blank line =
 * paragraph; URLs become links. Score / risk values get a colour. No banner or card — it still reads
 * like a clean text mail. Also strips the markup for the text/plain part. The modal preview shows this
 * same output.
 */
@Injectable({ providedIn: 'root' })
export class ReportEmailHtmlService {
  private static readonly url = /https?:\/\/[^\s<]+[^\s<.,;:!?)\]]/gi;
  private static readonly bold = /\*\*(.+?)\*\*/g;
  /** `**Label:** value` — a facts-table row. */
  private static readonly row = /^\*\*([^*]+?):\*\*\s*(.*)$/;
  private static readonly heading = /^##\s+(.+)$/;
  private static readonly bullet = /^\s*[•\-*]\s+(.+)$/;

  private static readonly font = "font-family:Calibri,'Segoe UI',Arial,Helvetica,sans-serif;";
  private static readonly ink = '#1f2937';
  private static readonly muted = '#64748b';

  /** Words whose colour tells the reader the state at a glance (score bands, risk levels, pass/fail). */
  private static readonly tones: Record<string, string> = {
    excellent: '#15803d',
    good: '#15803d',
    low: '#15803d',
    approved: '#15803d',
    warning: '#b45309',
    medium: '#b45309',
    'conditional approval': '#b45309',
    high: '#c2410c',
    'needs review': '#c2410c',
    critical: '#b91c1c',
    'not recommended': '#b91c1c',
  };

  /** The complete HTML document for the email. */
  renderDocument(markup: string): string {
    return (
      `<!DOCTYPE html><html><head><meta charset="utf-8"></head>` +
      `<body style="margin:0;padding:16px;background:#ffffff;">` +
      `<div style="${ReportEmailHtmlService.font}font-size:16px;line-height:1.55;color:${ReportEmailHtmlService.ink};max-width:800px;">` +
      `${this.renderContent(markup)}</div></body></html>`
    );
  }

  /** The message without the markup (for the text/plain part and plain-text readers). */
  toPlainText(markup: string): string {
    return markup
      .replace(/\r\n/g, '\n')
      .split('\n')
      .map((line) => line.replace(/^##\s+/, '').replace(ReportEmailHtmlService.bold, '$1'))
      .join('\n');
  }

  /** Headings, facts tables, bullet lists and paragraphs, in the order they appear. */
  private renderContent(markup: string): string {
    const html: string[] = [];
    let paragraph: string[] = [];
    let rows: string[] = [];
    let items: string[] = [];

    const flushParagraph = (): void => {
      if (paragraph.length) {
        html.push(`<p style="margin:0 0 12px;">${paragraph.join('<br>')}</p>`);
        paragraph = [];
      }
    };
    const flushRows = (): void => {
      if (rows.length) {
        html.push(
          `<table role="presentation" cellpadding="0" cellspacing="0" style="border-collapse:collapse;margin:0 0 14px;width:100%;">` +
            `${rows.join('')}</table>`,
        );
        rows = [];
      }
    };
    const flushItems = (): void => {
      if (items.length) {
        html.push(`<ul style="margin:0 0 12px 20px;padding:0;">${items.join('')}</ul>`);
        items = [];
      }
    };
    const flushAll = (): void => {
      flushParagraph();
      flushRows();
      flushItems();
    };

    for (const raw of markup.replace(/\r\n/g, '\n').split('\n')) {
      const line = raw.trimEnd();
      if (!line.trim()) {
        flushAll();
        continue;
      }
      const heading = ReportEmailHtmlService.heading.exec(line);
      if (heading) {
        flushAll();
        html.push(
          `<p style="margin:18px 0 8px;padding-bottom:4px;border-bottom:1px solid #e2e8f0;` +
            `font-size:13px;font-weight:700;letter-spacing:0.6px;text-transform:uppercase;color:${ReportEmailHtmlService.muted};">` +
            `${this.inline(heading[1])}</p>`,
        );
        continue;
      }
      const row = ReportEmailHtmlService.row.exec(line);
      if (row) {
        flushParagraph();
        flushItems();
        rows.push(
          `<tr>` +
            `<td style="padding:5px 14px 5px 0;width:165px;vertical-align:top;white-space:nowrap;font-weight:700;color:#0f172a;">${this.inline(row[1])}</td>` +
            `<td style="padding:5px 0;vertical-align:top;color:#334155;">${this.toned(row[1], this.inline(row[2]))}</td>` +
            `</tr>`,
        );
        continue;
      }
      const bullet = ReportEmailHtmlService.bullet.exec(line);
      if (bullet) {
        flushParagraph();
        flushRows();
        items.push(`<li style="margin:0 0 4px;">${this.inline(bullet[1])}</li>`);
        continue;
      }
      flushRows();
      flushItems();
      paragraph.push(this.inline(line));
    }
    flushAll();
    return html.join('');
  }

  /** Colours the state words of Score / Risk / Recommendation rows (e.g. Warning, Medium, Approved). */
  private toned(label: string, html: string): string {
    if (!/score|risk|recommendation|result/i.test(label)) {
      return html;
    }
    const words = Object.keys(ReportEmailHtmlService.tones).sort((a, b) => b.length - a.length).join('|');
    return html.replace(new RegExp(`\\b(${words})\\b`, 'gi'), (word) => {
      const color = ReportEmailHtmlService.tones[word.toLowerCase()];
      return `<span style="color:${color};font-weight:700;">${word}</span>`;
    });
  }

  /** Escapes a line, then applies **bold** and turns URLs into links. */
  private inline(text: string): string {
    return this.escape(text)
      .replace(ReportEmailHtmlService.bold, '<strong style="color:#0f172a;">$1</strong>')
      .replace(ReportEmailHtmlService.url, (url) => `<a href="${url}" style="color:#2563eb;">${url}</a>`);
  }

  private escape(text: string): string {
    return text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  }
}
