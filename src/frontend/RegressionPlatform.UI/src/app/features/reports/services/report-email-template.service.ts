import { Injectable } from '@angular/core';

import { displayCompareId } from '@features/compare/services/compare.service';

import {
  IReportEmailContent,
  IReportEmailContext,
  IReportEmailTemplate,
  ReportEmailTemplateId,
} from '../models/report-email.model';
import { IReportApiStat, IReportDetail } from '../models/report.model';
import { displayReportId } from './report.service';

/**
 * The fixed mail templates of the report Send Mail modal. Each renders a subject + a short message
 * from the report — the essentials only (report, builds, sprint, result, links); the details live in
 * the attached files. Uses the light markup the HTML renderer understands (`**bold**`, `## Heading`);
 * the sender can still edit the text.
 */
@Injectable({ providedIn: 'root' })
export class ReportEmailTemplateService {
  readonly templates: readonly IReportEmailTemplate[] = [
    {
      id: 'standard',
      name: 'Standard report',
      description: 'Report, builds, sprint, result in one line, summary and the links — the everyday report mail.',
      icon: 'description',
    },
    {
      id: 'brief',
      name: 'Executive brief',
      description: 'Two lines: score, risk level, breaking changes and the links.',
      icon: 'bolt',
    },
    {
      id: 'detailed',
      name: 'Detailed (per API)',
      description: 'Standard + the most changed APIs and every API with breaking changes.',
      icon: 'list_alt',
    },
    {
      id: 'signoff',
      name: 'Release sign-off',
      description: 'Standard + a go / no-go recommendation, asking the team to confirm.',
      icon: 'verified',
    },
  ];

  render(id: ReportEmailTemplateId, context: IReportEmailContext): IReportEmailContent {
    switch (id) {
      case 'brief':
        return this.brief(context);
      case 'detailed':
        return this.detailed(context);
      case 'signoff':
        return this.signoff(context);
      default:
        return this.standard(context);
    }
  }

  private standard(context: IReportEmailContext): IReportEmailContent {
    const body =
      `Hi team,\n\n` +
      this.intro(context) +
      this.essentials(context) +
      this.linksBlock(context) +
      `Please review the changes — the breaking changes in particular — before the release.\n\n` +
      this.signature();
    return { subject: this.subject(context), body };
  }

  private brief(context: IReportEmailContext): IReportEmailContent {
    const report = context.report;
    const body =
      `Hi team,\n\n` +
      `**${displayReportId(report.id)}** (${context.projectName}${this.sprint(report) ? `, ${this.sprint(report)}` : ''}): ` +
      `${report.runATitle} → ${report.runBTitle} — ` +
      `**${this.score(report)}** (${this.scoreBand(report.regressionScore)}), risk **${report.riskLevel}**, ` +
      `${this.n(report.changedCount + report.addedCount + report.removedCount)} of ${this.n(report.totalRequest)} requests differ, ` +
      `${this.n(report.failedCount)} failed, **${this.n(report.breakingApiCount)}** API(s) with breaking changes.\n\n` +
      this.linksBlock(context) +
      this.signature();
    return { subject: this.subject(context, 'Status'), body };
  }

  private detailed(context: IReportEmailContext): IReportEmailContent {
    const body =
      `Hi team,\n\n` +
      this.intro(context) +
      this.essentials(context) +
      this.topApisBlock(context.report) +
      this.breakingBlock(context.report) +
      this.linksBlock(context) +
      `Please review the changes — the breaking changes in particular — before the release.\n\n` +
      this.signature();
    return { subject: this.subject(context, 'Detailed'), body };
  }

  private signoff(context: IReportEmailContext): IReportEmailContent {
    const report = context.report;
    const body =
      `Hi team,\n\n` +
      `The regression compare for ${context.projectName} is complete — please review the result and confirm the release.\n\n` +
      this.essentials(context) +
      `## Recommendation\n` +
      `**Recommendation:** ${this.recommendation(report.riskLevel)} — ${this.recommendationReason(report)}\n\n` +
      this.linksBlock(context) +
      `Please reply to this email with your approval or any concerns.\n\n` +
      this.signature();
    return { subject: this.subject(context, 'Sign-off'), body };
  }

  // ---------------- blocks ----------------

  private subject(context: IReportEmailContext, kind = 'Regression Report'): string {
    const report = context.report;
    const sprint = this.sprint(report);
    return (
      `[${context.projectName}] ${kind} ${displayReportId(report.id)} — ` +
      `${report.runATitle} vs ${report.runBTitle}${sprint ? ` (${sprint})` : ''}`
    );
  }

  private intro(context: IReportEmailContext): string {
    const where = context.attachmentCount > 0 ? ' — the details are in the attached file(s)' : '';
    return `Please find the regression compare report for ${context.projectName} below${where}.\n\n`;
  }

  /**
   * The key facts as three short sections of `**Label:** value` rows (rendered as tables): the report,
   * the two runs (title, environment, language, run date, sprint) + the APIs covered + description, and
   * the result (score, risk, request counts, breaking APIs, summary).
   */
  private essentials(context: IReportEmailContext): string {
    const report = context.report;
    const description = report.runBDescription?.trim() || report.runADescription?.trim();
    const changes = report.changedCount + report.addedCount + report.removedCount;
    return (
      `## Report\n` +
      `**Report:** ${displayReportId(report.id)} — ${report.name}\n` +
      `**Project:** ${context.projectName}${this.sprint(report) ? ` · Sprint ${this.sprint(report)}` : ''}\n\n` +
      `## Compared runs\n` +
      `**Baseline (Run A):** ${this.runLine(report.runATitle, report.runAEnvironment, report.runALanguage, report.runADate, report.runASprint)}\n` +
      `**Current (Run B):** ${this.runLine(report.runBTitle, report.runBEnvironment, report.runBLanguage, report.runBDate, report.runBSprint)}\n` +
      `**APIs:** ${this.apiList(report)}\n` +
      (description ? `**Description:** ${description}\n` : '') +
      `\n## Result\n` +
      `**Score:** ${this.score(report)} (${this.scoreBand(report.regressionScore)})\n` +
      `**Risk level:** ${report.riskLevel}\n` +
      `**Requests:** ${this.n(report.totalRequest)} total · ${this.n(report.unchangedCount)} unchanged · ` +
      `${this.n(changes)} differ (${this.n(report.changedCount)} changed, ${this.n(report.addedCount)} added, ` +
      `${this.n(report.removedCount)} removed) · ${this.n(report.failedCount)} failed\n` +
      `**Breaking changes:** ${this.n(report.breakingApiCount)} API(s)\n` +
      `**Summary:** ${this.summary(context)}\n\n`
    );
  }

  /** One short summary: the stored AI summary's first sentences when there is one, else a factual line. */
  private summary(context: IReportEmailContext): string {
    const { report, ai } = context;
    if (ai?.summary.trim()) {
      return this.firstSentences(ai.summary.trim(), 240);
    }
    return report.breakingApiCount > 0
      ? `${this.n(report.breakingApiCount)} API(s) have backward-incompatible changes (fields removed or types changed) — see the attached report.`
      : 'No backward-incompatible change was detected.';
  }

  private topApisBlock(report: IReportDetail): string {
    const rows = report.apis
      .map((api) => ({ api, percent: this.changePercent(api) }))
      .filter((row) => row.percent > 0)
      .sort((a, b) => b.percent - a.percent)
      .slice(0, 5)
      .map(
        ({ api, percent }) =>
          `• **${api.apiName}** (${api.method} ${api.endpoint}): ${percent}% changed — ` +
          `${this.n(api.changedCount)} changed, ${this.n(api.addedCount)} added, ${this.n(api.removedCount)} removed, ${this.n(api.failedCount)} failed`,
      );
    return `## Most changed APIs\n${rows.length ? rows.join('\n') : '• None — every API is unchanged'}\n\n`;
  }

  private breakingBlock(report: IReportDetail): string {
    const rows = report.apis
      .filter((api) => api.breakingCount > 0)
      .sort((a, b) => b.breakingCount - a.breakingCount)
      .map((api) => `• **${api.apiName}** (${api.method} ${api.endpoint}) — ${this.n(api.breakingCount)} breaking change pattern(s)`);
    return `## APIs with breaking changes\n${rows.length ? rows.join('\n') : '• None'}\n\n`;
  }

  private linksBlock(context: IReportEmailContext): string {
    return (
      `## Links\n` +
      `**Compare ${displayCompareId(context.report.compareJobId)}:** ${context.compareUrl}\n` +
      `**Report ${displayReportId(context.report.id)}:** ${context.reportUrl}\n\n`
    );
  }

  private signature(): string {
    return `Best regards,\nRegression Platform`;
  }

  // ---------------- formatting ----------------

  /** One run in a line: **title** — environment · language · run date · sprint (the unknown parts left out). */
  private runLine(title: string, environment: string, language: string | null, date: string, sprint: string | null): string {
    const parts = [
      environment,
      language?.trim() ? `Language ${language.trim().toUpperCase()}` : '',
      `Ran ${this.date(date)}`,
      sprint?.trim() ? `Sprint ${sprint.trim()}` : '',
    ].filter(Boolean);
    return `**${title}** — ${parts.join(' · ')}`;
  }

  /** The APIs the report covers: up to 6 names, then "+N more", with the API and request counts. */
  private apiList(report: IReportDetail): string {
    const names = report.apis.map((api) => api.apiName);
    const shown = names.slice(0, 6).join(', ') + (names.length > 6 ? `, +${names.length - 6} more` : '');
    const counts = `${this.n(report.apis.length || report.totalApis)} API(s), ${this.n(report.totalRequest)} requests`;
    return names.length ? `${shown} (${counts})` : counts;
  }

  private date(iso: string): string {
    const date = new Date(iso);
    return Number.isNaN(date.getTime()) ? iso : date.toLocaleDateString('en-GB');
  }

  /** The sprint shown for the report: the candidate run's, else the baseline's. */
  private sprint(report: IReportDetail): string {
    return report.runBSprint?.trim() || report.runASprint?.trim() || '';
  }

  /** The leading sentences of a text up to about `max` characters (whole sentences when possible). */
  private firstSentences(text: string, max: number): string {
    if (text.length <= max) {
      return text;
    }
    const cut = text.slice(0, max);
    const end = Math.max(cut.lastIndexOf('. '), cut.lastIndexOf('.\n'));
    return end > max / 2 ? cut.slice(0, end + 1) : `${cut.trimEnd()}…`;
  }

  private changePercent(api: IReportApiStat): number {
    const changes = api.changedCount + api.addedCount + api.removedCount;
    return api.requestCount > 0 ? Math.round((changes / api.requestCount) * 100) : 0;
  }

  private score(report: IReportDetail): string {
    return `${Math.round(report.regressionScore * 10) / 10}%`;
  }

  private scoreBand(score: number): string {
    if (score >= 95) return 'Excellent';
    if (score >= 85) return 'Good';
    if (score >= 70) return 'Warning';
    return 'Critical';
  }

  private recommendation(risk: string): string {
    switch (risk) {
      case 'Low':
        return 'Approved';
      case 'Medium':
        return 'Conditional approval';
      case 'High':
        return 'Needs review';
      default:
        return 'Not recommended';
    }
  }

  private recommendationReason(report: IReportDetail): string {
    if (report.breakingApiCount === 0 && report.failedCount === 0) {
      return 'no breaking change and no failed request were found.';
    }
    const parts = [
      report.breakingApiCount > 0 ? `${this.n(report.breakingApiCount)} API(s) with breaking changes` : '',
      report.failedCount > 0 ? `${this.n(report.failedCount)} failed request(s)` : '',
    ].filter(Boolean);
    return `${parts.join(' and ')} — please review them before approving.`;
  }

  private n(value: number): string {
    return value.toLocaleString('en-US');
  }
}
