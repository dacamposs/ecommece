import { useRef, type ChangeEvent, type InputHTMLAttributes, type KeyboardEvent } from 'react'

import { formatPhone } from './formatPhone'

type PhoneInputProps = Omit<InputHTMLAttributes<HTMLInputElement>, 'type' | 'value' | 'onChange'> & {
  value: string
  onValueChange: (value: string) => void
}

export function PhoneInput({ value, onValueChange, onKeyDown, ...props }: PhoneInputProps) {
  const input = useRef<HTMLInputElement>(null)
  function update(raw: string, cursor: number) {
    const count = (raw.slice(0, cursor).match(/\d/g) ?? []).length
    const next = formatPhone(raw)
    onValueChange(next)
    requestAnimationFrame(() => {
      const element = input.current
      if (!element || document.activeElement !== element) return
      if (count === 0) { element.setSelectionRange(next.startsWith('+') ? 1 : 0, next.startsWith('+') ? 1 : 0); return }
      let seen = 0
      const index = [...next].findIndex(char => /\d/.test(char) && ++seen === count)
      const position = index < 0 ? next.length : index + 1
      element.setSelectionRange(position, position)
    })
  }
  function change(event: ChangeEvent<HTMLInputElement>) {
    update(event.target.value, event.target.selectionStart ?? event.target.value.length)
  }
  function keyDown(event: KeyboardEvent<HTMLInputElement>) {
    onKeyDown?.(event)
    const element = event.currentTarget
    const start = element.selectionStart
    if (event.defaultPrevented || event.key !== 'Backspace' || start === null || start !== element.selectionEnd || start === 0 || /\d/.test(element.value[start - 1])) return
    let index = start - 1
    while (index >= 0 && !/\d/.test(element.value[index])) index--
    if (index < 0) return
    event.preventDefault()
    update(element.value.slice(0, index) + element.value.slice(start), index)
  }
  return <input {...props} ref={input} type="tel" inputMode="tel" value={value} onChange={change} onKeyDown={keyDown} />
}
