import { z } from "zod";

export const AuthModeSchema = z.enum(["login", "register"]);
export type AuthMode = z.infer<typeof AuthModeSchema>;

export const AuthFormSchema = z.object({
    mode: AuthModeSchema,
    username: z.string().trim().optional(),
    email: z.string().trim().email("Введите корректный email"),
    password: z.string().min(6, "Минимум 6 символов"),
}).superRefine((data, ctx) => {
    if (data.mode === "register") {
        const name = data.username ?? "";
        if (name.length < 3) {
            ctx.addIssue({
                code: z.ZodIssueCode.custom,
                path: ["username"],
                message: "Имя пользователя — от 3 символов",
            });
        }
    }
});

export const AuthResponseSchema = z.object({
    token: z.string(),
    userId: z.string().uuid(),
    username: z.string(),
    email: z.string().email(),
});

export type AuthResponse = z.infer<typeof AuthResponseSchema>;