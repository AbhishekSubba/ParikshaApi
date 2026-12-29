/** Form messages are either translation keys ("admin.validation.price") or sentences from the server. This tells them apart. */
export function isTranslationKey(text: string): boolean {
  return /^[a-z][A-Za-z0-9]*(\.[A-Za-z0-9_]+)+$/.test(text);
}
