import { Navigate } from 'react-router'

// The email choices moved into Preferences; links to the old address (in emails, say) still work.
export default function NotificationSettingsMoved() {
  return <Navigate to="/settings/preferences" replace />
}
