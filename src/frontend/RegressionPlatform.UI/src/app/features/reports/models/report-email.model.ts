import { IReportAiAnalysis } from './report-ai.model';
import { IReportDetail } from './report.model';

/**
 * Whether the server can send report emails, from which address, the attachment cap, and the default
 * To / Cc lists (server config) pre-filled in the modal (mirrors the API).
 */
export interface IReportEmailSettings {
  configured: boolean;
  fromAddress: string | null;
  maxAttachmentMb: number;
  defaultTo: string[];
  defaultCc: string[];
}

/** Outcome of a sent report email (mirrors the API). */
export interface IReportEmailSendResult {
  recipientCount: number;
  ccCount: number;
  fromAddress: string;
}

export type ReportEmailTemplateId = 'standard' | 'brief' | 'detailed' | 'signoff';

/** One of the fixed mail templates the sender picks from (the rendered text stays editable). */
export interface IReportEmailTemplate {
  id: ReportEmailTemplateId;
  name: string;
  description: string;
  icon: string;
}

/** Everything a template needs to render its subject + message. */
export interface IReportEmailContext {
  report: IReportDetail;
  projectName: string;
  compareUrl: string;
  reportUrl: string;
  /** The stored AI analysis, when one has been generated (never triggers a fresh AI run). */
  ai: IReportAiAnalysis | null;
  /** How many exported report files will be attached (templates mention them). */
  attachmentCount: number;
}

/** A rendered template: the subject line and the plain-text message. */
export interface IReportEmailContent {
  subject: string;
  body: string;
}

/** What the sender composed: recipient lists + the (possibly edited) subject and message (both body variants). */
export interface IReportEmailDraft {
  to: string[];
  cc: string[];
  subject: string;
  /** The message as plain text (markup stripped) — the text/plain part. */
  body: string;
  /** The message rendered as the HTML email (title band, headings, bold, links). */
  htmlBody: string;
}

/** The exported report file to attach (already zipped when requested). */
export interface IReportEmailAttachment {
  blob: Blob;
  fileName: string;
}

/** The To / Cc lists remembered per project in this browser (only the additions to the server defaults). */
export interface IReportEmailRecipients {
  to: string[];
  cc: string[];
}
