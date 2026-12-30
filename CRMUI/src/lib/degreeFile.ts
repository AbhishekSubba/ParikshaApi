/** The same limits as the server, which checks them again and looks inside the file. */
export const DEGREE_MAX_MB = 5;
export const DEGREE_ACCEPT = '.pdf,.jpg,.jpeg,.png';

/** What is wrong with a chosen file, as a translation key, or null. */
export function degreeProblem(file: File | null): string | null {
  if (!file || file.size === 0) return 'apply.problem.noFile';
  if (!/\.(pdf|jpe?g|png)$/i.test(file.name)) return 'apply.problem.fileType';
  if (file.size > DEGREE_MAX_MB * 1024 * 1024) return 'apply.problem.fileSize';
  return null;
}
