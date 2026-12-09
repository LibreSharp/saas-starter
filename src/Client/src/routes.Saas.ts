import { index, layout, route, type RouteConfig } from '@react-router/dev/routes'

// The app's pages: each URL and the route module (in routes/) that renders it. A route module
// default-exports the page's component, and its `handle` gives the page title and whether search
// engines may index it (components/PageMeta.tsx). Each page's code loads when it's first visited.
// When you add a page, add its path to pages.ts too.
export default [
  index('routes/home.tsx'),
  // Starting-point legal documents: link to them with Legal:TermsUrl and Legal:PrivacyUrl.
  route('terms', 'routes/terms.tsx'),
  route('privacy', 'routes/privacy.tsx'),
  // Public content pages: the Markdown files in content/ (features/content, lib/contentFiles.ts).
  route('how-to', 'routes/how-to.tsx'),
  route('how-to/:slug', 'routes/how-to-post.tsx'),
  route('blog', 'routes/blog.tsx'),
  route('blog/:slug', 'routes/blog-post.tsx'),
  route('pricing', 'routes/pricing.tsx'),
  // Opened from links in emails, signed in or not.
  route('confirm-email', 'routes/confirm-email.tsx'),
  route('confirm-email-change', 'routes/confirm-email-change.tsx'),
  route('accept-invitation', 'routes/accept-invitation.tsx'),
  route('external-login', 'routes/external-login.tsx'),
  // A notification email's unsubscribe link; works signed in or not.
  route('unsubscribe', 'routes/unsubscribe.tsx'),
  // An organisation invitation's link: accept it, or create an account from it.
  route('join', 'routes/join.tsx'),
  // Signed-out pages; a signed-in user is sent on to the Todos.
  layout('routes/guest-only.tsx', [
    route('login', 'routes/login.tsx'),
    route('register', 'routes/register.tsx'),
    route('forgot-password', 'routes/forgot-password.tsx'),
    route('reset-password', 'routes/reset-password.tsx'),
  ]),
  // Pages that need a login; a signed-out user is sent to /login and brought back.
  layout('routes/require-auth.tsx', [
    route('todos', 'routes/todos.tsx'),
    // Where an AI assistant or another app sends someone to connect it (the API's OAuth server).
    route('connect/authorize', 'routes/connect-authorize.tsx'),
    // Settings: its tabs, inside its frame.
    layout('routes/settings.tsx', [
      route('settings', 'routes/settings-profile.tsx'),
      route('settings/security', 'routes/settings-security.tsx'),
      route('settings/notifications', 'routes/settings-notifications.tsx'),
      route('settings/preferences', 'routes/settings-preferences.tsx'),
    ]),
    // The current organisation: its tabs, inside its frame.
    layout('routes/organisation.tsx', [
      route('organisation', 'routes/organisation-general.tsx'),
      route('organisation/members', 'routes/organisation-members.tsx'),
      route('organisation/billing', 'routes/organisation-billing.tsx'),
      route('organisation/integrations', 'routes/organisation-integrations.tsx'),
    ]),
    route('organisation/new', 'routes/organisation-new.tsx'),
    // The back office: its sections, inside its frame (tabs).
    layout('routes/require-admin.tsx', [
      layout('routes/admin.tsx', [
        route('admin', 'routes/admin-dashboard.tsx'),
        route('admin/organisations', 'routes/admin-organisations.tsx'),
        route('admin/organisations/:id', 'routes/admin-organisation.tsx'),
        route('admin/users', 'routes/admin-users.tsx'),
        route('admin/features', 'routes/admin-features.tsx'),
        route('admin/audit', 'routes/admin-audit.tsx'),
        route('admin/failed-messages', 'routes/admin-failed-messages.tsx'),
      ]),
    ]),
  ]),
  route('*', 'routes/not-found.tsx'),
] satisfies RouteConfig
