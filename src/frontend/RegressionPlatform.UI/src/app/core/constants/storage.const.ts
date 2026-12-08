/**
 * Keys for browser storage (localStorage / sessionStorage).
 * Centralized to avoid duplicated/clashing string keys.
 */
export const StorageConstants = {
  theme: 'rp-theme',
  authToken: 'rp-auth-token',
  /** Live Data Result export: context-field rules (e.g. show the DTC next to a changed Definition). */
  liveDataContextRules: 'rp-live-data-context-rules',
  /** Runs list: show each run's description under its title ('1' / '0'). */
  runListShowDescription: 'rp-run-list-show-description',
  /** Report Send Mail: the To / Cc lists last used, per project (suffix `:<project code>`). */
  reportEmailRecipients: 'rp-report-email-recipients',
} as const;
