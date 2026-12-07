import { appName } from '../../components/PageMeta'
import { LegalDocument, LegalSection } from './LegalDocument'
import { operator } from './operator'

// /privacy: a starting point for your privacy policy, written in plain language. It is a template,
// not legal advice. It describes what the template itself collects; add everything your own
// features collect or share, delete what you don't use (analytics, payments, integrations), name
// your real suppliers, and have a lawyer check it for the places your people live (the GDPR, the
// UK, Thailand's PDPA, Australia's Privacy Act and others differ). Fill in operator.ts.
export function PrivacyPage() {
  return (
    <LegalDocument title="Privacy policy">
      <LegalSection title="1. Who we are">
        <p>
          {operator.name} runs {appName}, and decides how and why your personal data is used. You can write to us at{' '}
          <a className="underline underline-offset-4" href={`mailto:${operator.contactEmail}`}>{operator.contactEmail}</a>.
        </p>
      </LegalSection>

      <LegalSection title="2. What we collect">
        <ul>
          <li><strong>Your account:</strong> your email address, a name if you give one, a picture if you add one, and your password (stored only as a hash, never in a readable form). If you sign in with Google or GitHub, we get your email and name from them.</li>
          <li><strong>What you put in:</strong> the records, files and settings you create, and, for an organisation, who its members are and what role they have.</li>
          <li><strong>How you use it:</strong> your sign-ins, the devices and places signed in (an IP address and browser type), and an audit trail of important actions such as changing a password or a role.</li>
          <li><strong>Your choices:</strong> your preferences, which terms you accepted and when, and your cookie choice.</li>
          {/* Keep this item only if the app has paid plans. */}
          <li><strong>Payments:</strong> our payment provider handles your card details; we never see or store them. We keep your plan, invoices and the billing contact.</li>
        </ul>
      </LegalSection>

      <LegalSection title="3. Why we use it">
        <ul>
          <li>To provide the service you asked for: your account, your data, the emails that confirm and secure it, and the notifications you turn on (our contract with you).</li>
          <li>To keep it secure and fix problems: rate limiting, spotting misuse, backups and logs (our legitimate interest in running a safe service).</li>
          <li>To take payment and keep the records the law requires (a legal obligation).</li>
          <li>To send product news, or to measure how the service is used, only if you agree (your consent, which you can withdraw at any time in Settings or with Cookie settings).</li>
        </ul>
        <p>We don&rsquo;t sell your data, and we don&rsquo;t use it to train AI models.</p>
      </LegalSection>

      <LegalSection title="4. Who else sees it">
        <p>
          Only the people and companies that help us run the service, and only what they need. Fill in the ones you
          actually use:
        </p>
        <ul>
          <li><strong>Hosting:</strong> [your hosting provider and the country the servers are in].</li>
          <li><strong>Email:</strong> [your email provider], which delivers the messages we send you.</li>
          <li><strong>Payments:</strong> Stripe, if you buy a plan.</li>
          <li><strong>Analytics:</strong> [your analytics tool], only if you accept analytics cookies.</li>
        </ul>
        <p>
          Other members of an organisation you belong to can see your name, email and role in it, and what you share
          there. We may also have to share data if the law requires it. If data goes to a country with different
          privacy law, we use the safeguards the law asks for.
        </p>
      </LegalSection>

      <LegalSection title="5. Cookies">
        <p>
          We use a few cookies that the service needs to work, such as the one that keeps you signed in; these
          don&rsquo;t need your consent. Any others (for example analytics) are off until you accept them in the
          cookie banner, and you can change your mind at any time with Cookie settings in the footer.
        </p>
      </LegalSection>

      <LegalSection title="6. How long we keep it">
        <ul>
          <li>Your account and what you put in it: until you delete your account. Deleting it removes your data from the service, and from our backups as they expire (within [30] days).</li>
          <li>Security logs and the audit trail: [12] months.</li>
          <li>Invoices and payment records: as long as tax law requires, often several years.</li>
        </ul>
      </LegalSection>

      <LegalSection title="7. Your rights">
        <p>
          You can see and download your data (Settings, Download your data), correct it (Settings), delete your
          account (Settings), and change your marketing and cookie choices at any time. Depending on where you live
          you may also have the right to object to or limit some uses of your data, to move it to another service, and to
          complain to your data protection authority. Write to us and we&rsquo;ll reply within a month.
        </p>
      </LegalSection>

      <LegalSection title="8. Keeping it safe">
        <p>
          Connections are encrypted, passwords are hashed, access is limited to those who need it, and we keep
          backups. No service is perfectly secure. If a breach puts your data at risk, we&rsquo;ll tell you and the
          authorities as the law requires.
        </p>
      </LegalSection>

      <LegalSection title="9. Children">
        <p>
          The service isn&rsquo;t meant for children under 13 (or under 16 where the law sets that age), and we
          don&rsquo;t knowingly collect their data. If you think a child has given us theirs, write to us and we&rsquo;ll
          delete it.
        </p>
      </LegalSection>

      <LegalSection title="10. Changes">
        <p>
          We&rsquo;ll update this policy when we change what we do with your data. When a change matters, we&rsquo;ll
          tell you and ask you to accept the new version.
        </p>
      </LegalSection>
    </LegalDocument>
  )
}
