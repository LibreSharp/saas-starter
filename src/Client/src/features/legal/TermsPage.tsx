import { appName } from '../../components/PageMeta'
import { LegalDocument, LegalSection } from './LegalDocument'
import { operator } from './operator'

// /terms: a starting point for your terms of service, written in plain language. It is a template,
// not legal advice: read every section, delete what doesn't apply (paid plans, files, integrations),
// add what your product needs, and have a lawyer look at it before you launch. Fill in operator.ts.
export function TermsPage() {
  return (
    <LegalDocument title="Terms of service">
      <LegalSection title="1. About these terms">
        <p>
          These terms are the agreement between you and {operator.name} (&ldquo;we&rdquo;, &ldquo;us&rdquo;), who run{' '}
          {appName} (&ldquo;the service&rdquo;). By creating an account or using the service you agree to them. If you
          don&rsquo;t agree, please don&rsquo;t use it. If you use the service for an organisation, you confirm you can
          accept these terms for it.
        </p>
      </LegalSection>

      <LegalSection title="2. Your account">
        <ul>
          <li>You must be old enough to agree to a contract where you live, and at least 16 (or 13 with a parent&rsquo;s or guardian&rsquo;s permission, where the law allows it).</li>
          <li>Give accurate details, keep your password and any sign-in devices to yourself, and tell us at once if someone else may have used your account.</li>
          <li>You&rsquo;re responsible for what happens under your account, and for the people you invite to your organisation.</li>
        </ul>
      </LegalSection>

      <LegalSection title="3. Your content">
        <p>
          What you put into the service (your records, files, comments and so on) is yours. You give us permission to
          store it, process it and show it to the people you choose, only so we can run the service for you. We
          don&rsquo;t sell it, and we don&rsquo;t use it to train AI models. You&rsquo;re responsible for having the right
          to share what you upload.
        </p>
      </LegalSection>

      <LegalSection title="4. Using the service fairly">
        <p>Please don&rsquo;t:</p>
        <ul>
          <li>break the law, or use the service to harm, harass or deceive anyone;</li>
          <li>upload malware, or content you have no right to share;</li>
          <li>try to get into other people&rsquo;s accounts or data, or probe or overload the service;</li>
          <li>scrape it, resell it or build a competing service from it, except through any API we offer to you; or</li>
          <li>create accounts to get around a limit or a suspension.</li>
        </ul>
        <p>We may remove content or suspend an account that breaks these rules, and will tell you why where we can.</p>
      </LegalSection>

      {/* Keep this section only if the app has paid plans; otherwise delete it. */}
      <LegalSection title="5. Plans and payment">
        <p>
          Some features need a paid plan. Prices and what each plan includes are on our pricing page. Paid plans renew
          until you cancel, and you can cancel at any time from your organisation&rsquo;s billing page; you keep the
          plan until the end of the period you&rsquo;ve paid for. Payments are handled by our payment provider.
          Unless the law says otherwise, payments aren&rsquo;t refunded for the part of a period already used. We
          will tell you before we change a price, and the change applies from your next renewal.
        </p>
      </LegalSection>

      <LegalSection title="6. Availability and changes">
        <p>
          We work to keep the service running, but we can&rsquo;t promise it will always be available or free of
          errors. We may change or remove features, and will give reasonable notice of a change that matters to you.
          Keep your own copy of anything important: you can download your data from Settings.
        </p>
      </LegalSection>

      <LegalSection title="7. Ending your account">
        <p>
          You can delete your account at any time from Settings. We may suspend or close an account that breaks these
          terms or puts the service or other people at risk, and will give you notice first unless that isn&rsquo;t
          safe. When an account is closed we delete its data as described in our privacy policy.
        </p>
      </LegalSection>

      <LegalSection title="8. Our responsibility">
        <p>
          The service is provided &ldquo;as is&rdquo;. As far as the law allows, we aren&rsquo;t liable for losses that
          we couldn&rsquo;t reasonably have predicted, for lost profits or data, or for anything outside our
          reasonable control, and our total liability to you for any claim is limited to what you paid us in the 12
          months before it. Nothing in these terms limits liability that the law doesn&rsquo;t allow to be limited,
          such as for death or personal injury caused by negligence, or for fraud, or takes away rights you have as
          a consumer.
        </p>
      </LegalSection>

      <LegalSection title="9. Changes to these terms">
        <p>
          We may update these terms. When a change matters, we&rsquo;ll ask you to accept the new version the next time
          you use the service, and tell you what changed. If you don&rsquo;t accept, you can delete your account.
        </p>
      </LegalSection>

      <LegalSection title="10. Law and disputes">
        <p>
          These terms are governed by the law of {operator.country}. Courts there can settle disputes, though if you
          are a consumer you keep any right to go to the courts where you live. Please contact us first: most problems
          are quick to fix.
        </p>
      </LegalSection>

      <LegalSection title="11. Contact">
        <p>
          Questions about these terms: <a className="underline underline-offset-4" href={`mailto:${operator.contactEmail}`}>{operator.contactEmail}</a>.
        </p>
      </LegalSection>
    </LegalDocument>
  )
}
