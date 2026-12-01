export function passwordRules(password: string, confirmation: string) {
  return [
    { label: 'Pelo menos 12 caracteres', met: password.length >= 12 },
    { label: 'Pelo menos 1 caractere especial', met: /[^a-zA-Z0-9]/.test(password) },
    { label: 'Pelo menos 1 letra maiúscula', met: /[A-Z]/.test(password) },
    { label: 'Pelo menos 1 letra minúscula', met: /[a-z]/.test(password) },
    { label: 'Pelo menos 1 número', met: /[0-9]/.test(password) },
    { label: 'As duas senhas devem ser iguais', met: password.length > 0 && confirmation.length > 0 && password === confirmation },
  ]
}
