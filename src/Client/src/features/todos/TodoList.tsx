import { useState, type ReactNode } from 'react'
import { useCompleteTodo, useCreateTodo, useRemindTodo, useTodos } from './todoQueries'
import { useTodoRealtime } from './useTodoRealtime'
import { AttachFileButton, AttachmentList } from './TodoAttachments'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { NativeSelect, NativeSelectOption } from '@/components/ui/native-select'
import { Page } from '../../components/Page'
import { formatDateTime } from '@/lib/format'

// "Remind me" choices, in minutes.
const reminderChoices = [
  { minutes: 1, label: 'in 1 minute' },
  { minutes: 60, label: 'in 1 hour' },
  { minutes: 24 * 60, label: 'tomorrow' },
]

// With plans (--Auth saas), PlanTodoList passes what the organisation's plan allows: whether it
// includes reminders (if not, reminderUpsell shows instead of the "Remind me" menu), and a notice
// about its limits. Without plans, everything is on.
export interface TodoListProps {
  remindersEnabled?: boolean
  reminderUpsell?: ReactNode
  notice?: ReactNode
  onReminderSet?: () => void
}

export function TodoList({ remindersEnabled = true, reminderUpsell, notice, onReminderSet }: TodoListProps = {}) {
  const [title, setTitle] = useState('')
  const todos = useTodos()
  const createTodo = useCreateTodo()
  const completeTodo = useCompleteTodo()
  const remindTodo = useRemindTodo()
  // The last attachment upload, download or removal that failed.
  const [attachmentError, setAttachmentError] = useState<string | null>(null)

  // Live updates: refetch when this or another tab creates or completes a Todo, and collect
  // reminders as they come due.
  const { reminders, dismiss } = useTodoRealtime()

  function addTodo(event: React.FormEvent) {
    event.preventDefault()
    if (!title.trim()) return
    createTodo.mutate(title, { onSuccess: () => setTitle('') })
  }

  return (
    <Page title="Todos">

      {notice}

      <form onSubmit={addTodo} className="mb-4 flex gap-2">
        <Input
          className="flex-1"
          value={title}
          onChange={(event) => setTitle(event.target.value)}
          placeholder="What needs doing?"
        />
        <Button type="submit" disabled={createTodo.isPending}>
          Add
        </Button>
      </form>

      {reminders.map((reminder) => (
        <div
          key={reminder.todoId}
          role="alert"
          className="mb-4 flex items-center justify-between rounded-lg border border-amber-500/30 bg-amber-500/10 px-3 py-2 text-sm text-amber-900 dark:text-amber-200"
        >
          <span>Reminder: {reminder.title}</span>
          <Button variant="link" type="button" onClick={() => dismiss(reminder.todoId)} className="h-auto px-0">
            Dismiss
          </Button>
        </div>
      ))}

      {remindTodo.isSuccess && (
        <p role="status" className="mb-4 text-sm text-muted-foreground">
          Reminder set for {formatDateTime(remindTodo.data.remindAt)}.
        </p>
      )}
      {remindTodo.error && (
        <p role="alert" className="mb-4 text-sm text-destructive">
          {remindTodo.error.message}
        </p>
      )}

      {attachmentError && (
        <p role="alert" className="mb-4 text-sm text-destructive">
          {attachmentError}
        </p>
      )}

      {createTodo.error && (
        <p role="alert" className="mb-4 text-sm text-destructive">
          {createTodo.error.message}
        </p>
      )}

      {todos.isPending ? (
        <p className="text-muted-foreground">Loading…</p>
      ) : todos.isError ? (
        <p role="alert" className="text-destructive">
          {todos.error.message}
        </p>
      ) : todos.data.length === 0 ? (
        <div className="rounded-lg border border-dashed px-6 py-10 text-center">
          <p className="font-medium">Nothing to do yet</p>
          <p className="mx-auto mt-1 max-w-sm text-sm text-muted-foreground">
            Add a todo above. It shows up straight away in your other open tabs, and you can set a reminder or attach a file to it.
          </p>
        </div>
      ) : (
        <ul className="space-y-2">
          {todos.data.map((todo) => (
            <li key={todo.id} className="rounded-lg border bg-card px-3 py-2">
              <div className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1">
                <span className={todo.isComplete ? 'text-muted-foreground line-through' : ''}>
                  {todo.title}
                </span>
                {!todo.isComplete && (
                  <div className="flex flex-wrap items-center gap-3">
                    {remindersEnabled ? (
                      <NativeSelect
                        aria-label={`Remind me about ${todo.title}`}
                        value=""
                        onChange={(event) =>
                          remindTodo.mutate({ id: todo.id!, minutes: Number(event.target.value) }, { onSettled: onReminderSet })
                        }
                      >
                        <NativeSelectOption value="" disabled>
                          Remind me…
                        </NativeSelectOption>
                        {reminderChoices.map((choice) => (
                          <NativeSelectOption key={choice.minutes} value={choice.minutes}>
                            {choice.label}
                          </NativeSelectOption>
                        ))}
                      </NativeSelect>
                    ) : (
                      reminderUpsell
                    )}
                    <AttachFileButton todoId={todo.id!} title={todo.title ?? ''} onError={setAttachmentError} />
                    <Button variant="link"
                      type="button"
                      onClick={() => completeTodo.mutate(todo.id!)}
                      disabled={completeTodo.isPending}
                      className="h-auto px-0"
                    >
                      Complete
                    </Button>
                  </div>
                )}
              </div>
              <AttachmentList todoId={todo.id!} attachments={todo.attachments ?? []} onError={setAttachmentError} />
            </li>
          ))}
        </ul>
      )}
    </Page>
  )
}
