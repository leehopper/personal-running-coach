import { z } from 'zod'

// Use the generated registerRequestSchema for registration. Login only needs
// an email and password before the server verifies the credentials.
export const loginSchema = z.object({
  email: z.string().trim().min(1, 'Email is required.'),
  password: z.string().min(1, 'Password is required.'),
})

export type LoginFormValues = z.infer<typeof loginSchema>
