/** Typed access to Vite environment variables. */
export const env = {
  /**
   * True only when VITE_USE_MOCK_API=true: every function in src/api then returns mock data from src/mocks and never touches
   * the network. Without it (the default) the app calls the .NET API.
   */
  useMockApi: import.meta.env.VITE_USE_MOCK_API === 'true',
  /** Base URL of the .NET REST API (used only when useMockApi is false). The http profile of Pariksha.Api listens on port 5001. */
  apiBaseUrl: (import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5001/api/v1').replace(/\/+$/, ''),
  /**
   * The institute's slug, sent as X-Tenant until someone is signed in (used only when useMockApi is false).
   * "demo-institute" is the institute the API creates with Seed:DemoData. Only "npm run dev" has a default: a production build must set it.
   */
  tenantSlug: (import.meta.env.VITE_TENANT_SLUG ?? (import.meta.env.DEV ? 'demo-institute' : '')).trim().toLowerCase(),
  /**
   * True to sign in by email through POST /auth/dev-login. The API only has that route in Development with Auth:EnableDevLogin=true.
   * On by default for "npm run dev" and never for a production build, unless VITE_DEV_LOGIN says otherwise.
   */
  devLogin: (import.meta.env.VITE_DEV_LOGIN ?? (import.meta.env.DEV ? 'true' : 'false')) === 'true',
} as const;
