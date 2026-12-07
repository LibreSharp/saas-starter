import { useState } from 'react'
import { Link } from 'react-router'
import { Badge } from '@/components/ui/badge'
import { Input } from '@/components/ui/input'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { ErrorText } from '../../components/Messages'
import { OrganisationAvatar } from '../account/UserAvatar'
import { Section } from '../../components/Section'
import { useAdminOrganisations } from './backOfficeQueries'
import { Pager } from './Pager'
import { formatDate } from '@/lib/format'

// /admin/organisations: every organisation, by name, with its plan.
export function OrganisationsPage() {
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const organisations = useAdminOrganisations(search, page)

  return (
    <Section stacked description="Every organisation, with its plan. Open one to change its plan, features or notes.">
      <Input
        type="search"
        placeholder="Search by name"
        value={search}
        onChange={(event) => {
          setSearch(event.target.value)
          setPage(1)
        }}
        className="mb-2"
      />
      <ErrorText error={organisations.error} />
      {organisations.data && (
        <>
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Name</TableHead>
                <TableHead>Plan</TableHead>
                <TableHead className="text-right">Members</TableHead>
                <TableHead>Created</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {organisations.data.organisations.map((organisation) => (
                <TableRow key={organisation.id}>
                  <TableCell>
                    <span className="inline-flex items-center gap-2 align-middle">
                      <OrganisationAvatar size="sm" name={organisation.name} logoUrl={organisation.logoUrl} />
                      <Link to={`/admin/organisations/${organisation.id}`} className="font-medium text-primary underline underline-offset-4">
                        {organisation.name}
                      </Link>
                    </span>
                    {organisation.suspended && (
                      <Badge variant="destructive" className="ml-2">
                        Suspended
                      </Badge>
                    )}
                  </TableCell>
                  <TableCell>
                    {organisation.planName} <span className="text-muted-foreground">· {organisation.status}</span>
                  </TableCell>
                  <TableCell className="text-right tabular-nums">{organisation.members}</TableCell>
                  <TableCell>{formatDate(organisation.createdAt)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
          {organisations.data.organisations.length === 0 && <p className="py-3 text-sm text-muted-foreground">No organisations found.</p>}
          <Pager total={organisations.data.total} noun="organisation" page={page} pageSize={organisations.data.pageSize} onChange={setPage} />
        </>
      )}
    </Section>
  )
}
