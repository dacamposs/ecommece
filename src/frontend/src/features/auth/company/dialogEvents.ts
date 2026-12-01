export function isOwnDialogEvent(event: { target: EventTarget | null; currentTarget: EventTarget | null }) {
  return event.target === event.currentTarget
}
