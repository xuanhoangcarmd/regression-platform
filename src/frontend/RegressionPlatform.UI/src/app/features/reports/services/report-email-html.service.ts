import { Injectable } from '@angular/core';

/**
 * Renders the message composed in the Send Mail modal — text with a tiny markup: `**bold**`,
 * `## Heading` (a bold line), blank line = paragraph — into the HTML part of the email. The result
 * looks like the plain-text mail (no banner, no card): same lines, same bullets, just bold where
 * marked and clickable links. Also strips that markup for the text/plain part. The preview in the
 * modal and the email use this same output.
 */
@Injectable({ providedIn: 'root' })
export class ReportEmailHtmlService {
  private static readonly url = /https?:\/\/[^\s<]+[^\s<.,;:!?)\]]/gi;
  private static readonly bold = /\*\*(.+?)\*\*/g;

  /** The complete HTML document for the email. */
  renderDocument(markup: string): string {
    return (
      `<!DOCTYPE html><html><head><meta charset="utf-8"></head>` +
      `<body style="margin:0;padding:16px;background:#ffffff;">` +
      `<div style="font-family:Calibri,'Segoe UI',Arial,Helvetica,sans-serif;font-size:14px;line-height:1.5;color:#1f2937;max-width:760px;">` +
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

  /** Paragraphs (blank-line separated) with their lines kept; `## ` lines become bold lines. */
  private renderContent(markup: string): string {
    const html: string[] = [];
    let lines: string[] = [];
    const flush = (): void => {
      if (lines.length) {
        html.push(`<p style="margin:0 0 12px;">${lines.join('<br>')}</p>`);
        lines = [];
      }
    };

    for (const raw of markup.replace(/\r\n/g, '\n').split('\n')) {
      const line = raw.trimEnd();
      if (!line.trim()) {
        flush();
        continue;
      }
      const heading = /^##\s+(.+)$/.exec(line);
      lines.push(heading ? `<strong>${this.inline(heading[1])}</strong>` : this.inline(line));
    }
    flush();
    return html.join('');
  }

  /** Escapes a line, then applies **bold** and turns URLs into links. */
  private inline(text: string): string {
    return this.escape(text)
      .replace(ReportEmailHtmlService.bold, '<strong>$1</strong>')
      .replace(ReportEmailHtmlService.url, (url) => `<a href="${url}" style="color:#2563eb;">${url}</a>`);
  }

  private escape(text: string): string {
    return text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  }
}
