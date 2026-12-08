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
 * The fixed mail templates of the report Send Mail modal. Each renders a subject + message from the
 * report (builds, sprint, compare result, summary, links…) using the light markup the HTML renderer
 * understands (`## Heading`, `**bold**`, `• item`); the sender can still edit the text.
 */
@Injectable({ providedIn: 'root' })
export class ReportEmailTemplateService {
  readonly templates: readonly IReportEmailTemplate[] = [
    {
      id: 'standard',
      name: 'Standard report',
      description: 'Builds, sprint, description, compare result, summary and the links — the everyday report mail.',
      icon: 'description',
    },
    {
      id: 'brief',
      name: 'Executive brief',
      description: 'A short status: score, risk level, breaking changes and the links.',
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
      description: 'Result + a go / no-go recommendation, asking the team to confirm.',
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
      `Please find below the regression compare report for ${context.projectName}.\n\n` +
      this.buildsBlock(context) +
      this.resultBlock(context.report) +
      this.summaryBlock(context) +
      this.linksBlock(context) +
      this.attachmentLine(context) +
      `Please review the changes — the breaking changes in particular — before the release.\n\n` +
      this.signature();
    return { subject: this.subject(context), body };
  }

  private brief(context: IReportEmailContext): IReportEmailContent {
    const report = context.report;
    const body =
      `Hi team,\n\n` +
      `Quick status of the regression compare ${displayReportId(report.id)} (${context.projectName}` +
      `${this.sprint(report) ? `, sprint ${this.sprint(report)}` : ''}): ` +
      `${report.runATitle} → ${report.runBTitle}.\n\n` +
      `• **Regression score:** ${this.score(report)} (${this.scoreBand(report.regressionScore)}) · **Risk level:** ${report.riskLevel}\n` +
      `• **${this.n(report.unchangedCount)} of ${this.n(report.totalRequest)}** requests unchanged across ${this.n(report.totalApis)} APIs\n` +
      `• **Changed** ${this.n(report.changedCount)} · **Added** ${this.n(report.addedCount)} · **Removed** ${this.n(report.removedCount)} · **Failed** ${this.n(report.failedCount)}\n` +
      `• **APIs with breaking changes:** ${this.n(report.breakingApiCount)}\n\n` +
      this.linksBlock(context) +
      this.attachmentLine(context) +
      this.signature();
    return { subject: this.subject(context, 'Status'), body };
  }

  private detailed(context: IReportEmailContext): IReportEmailContent {
    const body =
      `Hi team,\n\n` +
      `Please find below the detailed regression compare report for ${context.projectName}.\n\n` +
      this.buildsBlock(context) +
      this.resultBlock(context.report) +
      this.summaryBlock(context) +
      this.topApisBlock(context.report) +
      this.breakingBlock(context.report) +
      this.linksBlock(context) +
      this.attachmentLine(context) +
      `Please review the changes — the breaking changes in particular — before the release.\n\n` +
      this.signature();
    return { subject: this.subject(context, 'Detailed'), body };
  }

  private signoff(context: IReportEmailContext): IReportEmailContent {
    const report = context.report;
    const body =
      `Hi team,\n\n` +
      `The regression compare for ${context.projectName} is complete — please review the result below and confirm the release.\n\n` +
      this.buildsBlock(context) +
      this.resultBlock(report) +
      this.summaryBlock(context) +
      `## Recommendation\n` +
      `**${this.recommendation(report.riskLevel)}** — ${this.recommendationReason(report)}\n\n` +
      this.linksBlock(context) +
      this.attachmentLine(context) +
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

  private buildsBlock(context: IReportEmailContext): string {
    const report = context.report;
    const description = report.runBDescription?.trim() || report.runADescription?.trim() || '(none)';
    return (
      `**Report:** ${displayReportId(report.id)} — ${report.name}\n` +
      `**Project:** ${context.projectName} · **Sprint:** ${this.sprint(report) || '(not set)'}\n` +
      `**Generated:** ${this.date(report.generatedDate)}\n\n` +
      `## Compared builds\n` +
      `• **Baseline (Run A):** ${this.runLine(report.runATitle, report.runAEnvironment, report.runASprint)}\n` +
      `• **Candidate (Run B):** ${this.runLine(report.runBTitle, report.runBEnvironment, report.runBSprint)}\n` +
      `• **Description:** ${description}\n\n`
    );
  }

  private resultBlock(report: IReportDetail): string {
    const total = Math.max(report.totalRequest, 1);
    const pct = (count: number): string => `${Math.round((count / total) * 1000) / 10}%`;
    return (
      `## Compare result\n` +
      `• **Regression score:** ${this.score(report)} (${this.scoreBand(report.regressionScore)}) · **Risk level:** ${report.riskLevel}\n` +
      `• **Total requests:** ${this.n(report.totalRequest)} across ${this.n(report.totalApis)} APIs\n` +
      `• **Unchanged:** ${this.n(report.unchangedCount)} (${pct(report.unchangedCount)})\n` +
      `• **Changed:** ${this.n(report.changedCount)} (${pct(report.changedCount)}) · **Added:** ${this.n(report.addedCount)} · ` +
      `**Removed:** ${this.n(report.removedCount)} · **Failed:** ${this.n(report.failedCount)}\n` +
      `• **APIs with breaking changes:** ${this.n(report.breakingApiCount)}\n\n`
    );
  }

  /** The stored AI summary when there is one (with its key findings), else a factual summary from the counts. */
  private summaryBlock(context: IReportEmailContext): string {
    const { report, ai } = context;
    if (ai) {
      const findings = ai.findings.slice(0, 5).map((finding) => `• ${finding}`);
      return (
        `## Summary (AI)\n${ai.summary.trim()}\n\n` +
        (findings.length ? `**Key findings:**\n${findings.join('\n')}\n\n` : '') +
        (ai.recommendation ? `**Recommendation:** ${ai.recommendation.trim()}\n\n` : '')
      );
    }
    const changes = report.changedCount + report.addedCount + report.removedCount;
    const breaking =
      report.breakingApiCount > 0
        ? `${this.n(report.breakingApiCount)} API(s) have backward-incompatible changes (fields removed or types changed).`
        : 'No backward-incompatible change was detected.';
    return (
      `## Summary\n` +
      `${this.n(report.unchangedCount)} of ${this.n(report.totalRequest)} requests returned the same response in both builds; ` +
      `${this.n(changes)} differ (${this.n(report.changedCount)} changed, ${this.n(report.addedCount)} added, ` +
      `${this.n(report.removedCount)} removed) and ${this.n(report.failedCount)} failed. ${breaking}\n\n`
    );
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
      `• **Compare ${displayCompareId(context.report.compareJobId)}:** ${context.compareUrl}\n` +
      `• **Report ${displayReportId(context.report.id)}:** ${context.reportUrl}\n\n`
    );
  }

  private attachmentLine(context: IReportEmailContext): string {
    if (context.attachmentCount <= 0) {
      return '';
    }
    return context.attachmentCount === 1
      ? `**Attachment:** the exported report file is attached to this email.\n\n`
      : `**Attachments:** ${context.attachmentCount} exported report files are attached to this email.\n\n`;
  }

  private signature(): string {
    return `Best regards,\nRegression Platform`;
  }

  // ---------------- formatting ----------------

  private runLine(title: string, environment: string, sprint: string | null): string {
    const tags = [environment, sprint ? `sprint ${sprint}` : ''].filter(Boolean).join(', ');
    return tags ? `${title} [${tags}]` : title;
  }

  /** The sprint shown for the report: the candidate run's, else the baseline's. */
  private sprint(report: IReportDetail): string {
    return report.runBSprint?.trim() || report.runASprint?.trim() || '';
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
      return 'No breaking change and no failed request were found.';
    }
    const parts = [
      report.breakingApiCount > 0 ? `${this.n(report.breakingApiCount)} API(s) with breaking changes` : '',
      report.failedCount > 0 ? `${this.n(report.failedCount)} failed request(s)` : '',
    ].filter(Boolean);
    return `Based on ${parts.join(' and ')} — please review them before approving.`;
  }

  private n(value: number): string {
    return value.toLocaleString('en-US');
  }

  private date(iso: string): string {
    const date = new Date(iso);
    return Number.isNaN(date.getTime()) ? iso : date.toLocaleString('en-GB');
  }
}
