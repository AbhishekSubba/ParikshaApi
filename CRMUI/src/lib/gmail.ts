/**
 * Students sign in with Google, so the email the institute enters must be a Gmail address.
 * The same rule is used by the Add student form, the Excel import and the mock API.
 */
export const GMAIL_PATTERN = /^[a-z0-9._%+-]+@(gmail|googlemail)\.com$/i;

export function isGmail(email: string): boolean {
  return GMAIL_PATTERN.test(email.trim());
}
