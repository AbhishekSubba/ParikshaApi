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
   * The OAuth client id of the Google sign-in button (it is public). Without it the button is not shown, so a production build needs it.
   */
  googleClientId: (import.meta.env.VITE_GOOGLE_CLIENT_ID ?? '').trim(),
  /**
   * True to sign in by email through POST /auth/dev-login. The API only has that route in Development with Auth:EnableDevLogin=true.
   * On by default for "npm run dev" and never for a production build, unless VITE_DEV_LOGIN says otherwise.
   */
  devLogin: (import.meta.env.VITE_DEV_LOGIN ?? (import.meta.env.DEV ? 'true' : 'false')) === 'true',
} as const;
