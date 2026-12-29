/** Adds a query string to a path. Leaves out empty values so "?exam=&page=1" never reaches the server. */
export function withQuery(path: string, params: object): string {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value === undefined || value === null || value === '') continue;
    search.set(key, String(value));
  }
  const text = search.toString();
  return text.length > 0 ? `${path}?${text}` : path;
}
