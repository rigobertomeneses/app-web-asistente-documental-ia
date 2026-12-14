export interface LoginFields {
  email: string
  password: string
}

export type LoginFieldErrors = Partial<Record<keyof LoginFields, 'required' | 'email'>>

// Deliberately loose: the API is the authority; this only catches typos before a round trip.
const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
const REQUIRED = 'required'

export function validateLogin(fields: LoginFields): LoginFieldErrors {
  const errors: LoginFieldErrors = {}
  const email = fields.email.trim()
  if (!email) errors.email = REQUIRED
  else if (!EMAIL.test(email)) errors.email = 'email'
  if (!fields.password) errors.password = REQUIRED
  return errors
}
