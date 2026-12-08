import { Injectable } from '@angular/core';

/** Header details shown in the email's title band. */
export interface IReportEmailHtmlMeta {
  projectName: string;
  reportId: string;
}

/**
 * Renders the message composed in the Send Mail modal — plain text with a tiny markup: `## Heading`,
 * `**bold**`, `• item` / `- item` bullets, blank line = paragraph — into the HTML email (title band,
 * white card, styled headings / lists / links, footer), and strips that markup for the text/plain part.
 * The preview in the modal and the email use this same output.
 */
@Injectable({ providedIn: 'root' })
export class ReportEmailHtmlService {
  private static readonly url = /https?:\/\/[^\s<]+[^\s<.,;:!?)\]]/gi;
  private static readonly bold = /\*\*(.+?)\*\*/g;

  /** The complete HTML document for the email. */
  renderDocument(markup: string, meta: IReportEmailHtmlMeta): string {
    const content = this.renderContent(markup);
    const title = `${this.escape(meta.projectName)} · ${this.escape(meta.reportId)}`;
    return (
      `<!DOCTYPE html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width"></head>` +
      `<body style="margin:0;padding:0;background:#f1f5f9;">` +
      `<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f1f5f9;padding:24px 12px;"><tr><td align="center">` +
      `<table role="presentation" width="640" cellpadding="0" cellspacing="0" style="max-width:640px;width:100%;background:#ffffff;border-radius:12px;overflow:hidden;font-family:'Segoe UI',Arial,Helvetica,sans-serif;">` +
      `<tr><td style="background:#0f172a;padding:18px 28px;">` +
      `<table role="presentation" width="100%" cellpadding="0" cellspacing="0"><tr>` +
      `<td style="color:#ffffff;font-size:16px;font-weight:700;letter-spacing:0.2px;">Regression Platform</td>` +
      `<td align="right" style="color:#94a3b8;font-size:12px;">${title}</td>` +
      `</tr></table></td></tr>` +
      `<tr><td style="padding:24px 28px 8px;color:#334155;font-size:14px;line-height:1.55;">${content}</td></tr>` +
      `<tr><td style="background:#f8fafc;border-top:1px solid #e2e8f0;padding:14px 28px;color:#94a3b8;font-size:11px;line-height:1.5;">` +
      `Sent by Regression Platform · Regression compare report. The links open the Compare and Report pages.` +
      `</td></tr></table></td></tr></table></body></html>`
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

  /** The message body as HTML blocks (headings, paragraphs, bullet lists). */
  private renderContent(markup: string): string {
    const html: string[] = [];
    let paragraph: string[] = [];
    let list: string[] = [];

    const flushParagraph = (): void => {
      if (paragraph.length) {
        html.push(`<p style="margin:0 0 12px;">${paragraph.join('<br>')}</p>`);
        paragraph = [];
      }
    };
    const flushList = (): void => {
      if (list.length) {
        html.push(`<ul style="margin:0 0 12px 20px;padding:0;">${list.join('')}</ul>`);
        list = [];
      }
    };

    for (const raw of markup.replace(/\r\n/g, '\n').split('\n')) {
      const line = raw.trimEnd();
      if (!line.trim()) {
        flushParagraph();
        flushList();
        continue;
      }
      const heading = /^##\s+(.+)$/.exec(line);
      if (heading) {
        flushParagraph();
        flushList();
        html.push(
          `<h2 style="margin:18px 0 8px;padding-bottom:4px;border-bottom:1px solid #e2e8f0;font-size:15px;font-weight:700;color:#0f172a;">` +
            `${this.inline(heading[1])}</h2>`,
        );
        continue;
      }
      const bullet = /^\s*[•\-*]\s+(.+)$/.exec(line);
      if (bullet) {
        flushParagraph();
        list.push(`<li style="margin:0 0 4px;">${this.inline(bullet[1])}</li>`);
        continue;
      }
      flushList();
      paragraph.push(this.inline(line));
    }
    flushParagraph();
    flushList();
    return html.join('');
  }

  /** Escapes a line, then applies **bold** and turns URLs into links. */
  private inline(text: string): string {
    return this.escape(text)
      .replace(ReportEmailHtmlService.bold, '<strong style="color:#0f172a;">$1</strong>')
      .replace(ReportEmailHtmlService.url, (url) => `<a href="${url}" style="color:#4f46e5;text-decoration:underline;">${url}</a>`);
  }

  private escape(text: string): string {
    return text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  }
}
