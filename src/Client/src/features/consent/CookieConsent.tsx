import { useEffect, useId, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Label } from '@/components/ui/label'
import { chooseConsent, closeConsentSettings, openConsentSettings, useConsent, type ConsentChoice } from './consent'
import { useConsentOptions } from './consentQueries'
import { applyConsent } from './tagManager'

// Asks each visitor which optional cookies they accept, when the app uses Google Tag Manager
// (Analytics:GoogleTagManagerId; without it the app sets no cookies that need consent, so this
// shows nothing), and loads Tag Manager once they accept some. Refusing is one click, like
// accepting, as the GDPR expects. Describe your own tags in the text below.
export function CookieConsent() {
  const options = useConsentOptions()
  const containerId = options.data?.googleTagManagerId ?? null
  const { choice, editing } = useConsent(options.data?.version)

  useEffect(() => {
    if (containerId && choice) applyConsent(containerId, choice)
  }, [containerId, choice])

  if (!containerId || !options.data || (choice && !editing)) return null
  return <ConsentBanner version={options.data.version} current={choice} editing={editing} />
}

function ConsentBanner({ version, current, editing }: { version: number; current: ConsentChoice | null; editing: boolean }) {
  const [choosing, setChoosing] = useState(editing)
  const titleId = useId()
  const choose = (choice: ConsentChoice) => chooseConsent(version, choice)

  return (
    <section
      aria-labelledby={titleId}
      className="fixed inset-x-0 bottom-0 z-50 border-t bg-background p-4 shadow-lg sm:inset-x-auto sm:right-4 sm:bottom-4 sm:max-w-md sm:rounded-lg sm:border"
    >
      <h2 id={titleId} className="font-semibold">
        Cookies
      </h2>
      <p className="mt-1 text-sm text-muted-foreground">
        We use cookies the site needs to work. With your permission, we'd also use cookies to see how the site is used
        and to measure our marketing. You can change your mind at any time with "Cookie settings" at the bottom of the
        page.
      </p>
      {choosing || editing ? (
        <ChooseCookies
          initial={current ?? { analytics: false, marketing: false }}
          onSave={choose}
          onCancel={editing ? closeConsentSettings : () => setChoosing(false)}
        />
      ) : (
        <div className="mt-3 flex flex-wrap justify-end gap-2">
          <Button variant="ghost" size="sm" onClick={() => setChoosing(true)}>
            Choose
          </Button>
          <Button variant="outline" size="sm" onClick={() => choose({ analytics: false, marketing: false })}>
            Reject all
          </Button>
          <Button size="sm" onClick={() => choose({ analytics: true, marketing: true })}>
            Accept all
          </Button>
        </div>
      )}
    </section>
  )
}

function ChooseCookies({
  initial,
  onSave,
  onCancel,
}: {
  initial: ConsentChoice
  onSave: (choice: ConsentChoice) => void
  onCancel: () => void
}) {
  const [choice, setChoice] = useState(initial)
  return (
    <form
      className="mt-3 space-y-3"
      onSubmit={(event) => {
        event.preventDefault()
        onSave(choice)
      }}
    >
      <CookieOption
        label="Necessary"
        description="Keep the site working, such as remembering these choices. Always on."
        checked
        disabled
      />
      <CookieOption
        label="Analytics"
        description="Count visits and see which pages are used, so we can improve the site."
        checked={choice.analytics}
        onChange={(analytics) => setChoice({ ...choice, analytics })}
      />
      <CookieOption
        label="Marketing"
        description="Measure and personalise our advertising."
        checked={choice.marketing}
        onChange={(marketing) => setChoice({ ...choice, marketing })}
      />
      <div className="flex justify-end gap-2">
        <Button type="button" variant="ghost" size="sm" onClick={onCancel}>
          Cancel
        </Button>
        <Button type="submit" size="sm">
          Save choices
        </Button>
      </div>
    </form>
  )
}

function CookieOption({
  label,
  description,
  checked,
  disabled,
  onChange,
}: {
  label: string
  description: string
  checked: boolean
  disabled?: boolean
  onChange?: (checked: boolean) => void
}) {
  const id = useId()
  return (
    <div className="flex items-start gap-3">
      <Checkbox
        id={id}
        checked={checked}
        disabled={disabled}
        aria-describedby={`${id}-description`}
        onCheckedChange={(value) => onChange?.(value === true)}
        className="mt-0.5"
      />
      <div>
        <Label htmlFor={id}>{label}</Label>
        <p id={`${id}-description`} className="text-sm text-muted-foreground">
          {description}
        </p>
      </div>
    </div>
  )
}

// "Cookie settings" for the footer (and Settings), where people can change their mind; only when there's
// something to choose.
export function CookieSettingsLink() {
  const options = useConsentOptions()
  if (!options.data?.googleTagManagerId) return null
  return (
    <button type="button" className="underline-offset-4 hover:underline" onClick={openConsentSettings}>
      Cookie settings
    </button>
  )
}
