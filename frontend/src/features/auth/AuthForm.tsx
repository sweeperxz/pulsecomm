import { useActionState, useState } from "react";
import { useFormStatus } from "react-dom";
import {
    AuthFormSchema,
    AuthResponseSchema,
    type AuthMode,
    type AuthResponse,
} from "./schemas";

type AuthFormState = {
    error: string | null;
    fieldErrors: Partial<Record<"username" | "email" | "password", string>>;
};

const initialState: AuthFormState = {
    error: null,
    fieldErrors: {},
};

const API_BASE_URL = import.meta.env.VITE_API_URL ?? "http://localhost:5209";

function SubmitButton({ mode }: { mode: AuthMode }) {
    const { pending } = useFormStatus();
    const label = mode === "login" ? "Войти" : "Зарегистрироваться";

    return (
        <button type="submit" disabled={pending}>
            {pending ? "Отправляем..." : label}
        </button>
    );
}

export function AuthForm({ onAuthenticated }: { onAuthenticated: (auth: AuthResponse) => void }) {
    const [mode, setMode] = useState<AuthMode>("login");

    async function submitAction(
        _prevState: AuthFormState,
        formData: FormData
    ): Promise<AuthFormState> {
        const raw = {
            mode,
            username: formData.get("username")?.toString() ?? "",
            email: formData.get("email")?.toString() ?? "",
            password: formData.get("password")?.toString() ?? "",
        };

        const parsed = AuthFormSchema.safeParse(raw);
        if (!parsed.success) {
            const fieldErrors: AuthFormState["fieldErrors"] = {};
            for (const issue of parsed.error.issues) {
                const field = issue.path[0];
                if (field === "username" || field === "email" || field === "password") {
                    fieldErrors[field] = issue.message;
                }
            }
            return { error: null, fieldErrors };
        }

        const endpoint = mode === "login" ? "/api/auth/login" : "/api/auth/register";
        const body =
            mode === "login"
                ? { email: parsed.data.email, password: parsed.data.password }
                : {
                    username: parsed.data.username,
                    email: parsed.data.email,
                    password: parsed.data.password,
                };

        try {
            const res = await fetch(`${API_BASE_URL}${endpoint}`, {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(body),
            });

            if (!res.ok) {
                if (res.status === 401) {
                    return { error: "Неверный email или пароль.", fieldErrors: {} };
                }
                if (res.status === 409) {
                    return { error: "Такой email или username уже занят.", fieldErrors: {} };
                }
                return { error: `Ошибка сервера (${res.status}).`, fieldErrors: {} };
            }

            const json: unknown = await res.json();
            const authData = AuthResponseSchema.parse(json);
            localStorage.setItem("pulsecomm_token", authData.token);
            onAuthenticated(authData);
            return initialState;
        } catch {
            return { error: "Нет связи с сервером.", fieldErrors: {} };
        }
    }

    const [state, formAction] = useActionState(submitAction, initialState);

    return (
        <section style={{ maxWidth: 380 }}>
            <div style={{ display: "flex", gap: 8, marginBottom: 16 }}>
                <button type="button" onClick={() => setMode("login")} disabled={mode === "login"}>
                    Вход
                </button>
                <button type="button" onClick={() => setMode("register")} disabled={mode === "register"}>
                    Регистрация
                </button>
            </div>

            <form action={formAction} style={{ display: "grid", gap: 12 }}>
                {mode === "register" && (
                    <label style={{ display: "grid", gap: 4 }}>
                        <span>Username</span>
                        <input name="username" type="text" placeholder="max_dev" />
                        {state.fieldErrors.username && (
                            <small style={{ color: "crimson" }}>{state.fieldErrors.username}</small>
                        )}
                    </label>
                )}

                <label style={{ display: "grid", gap: 4 }}>
                    <span>Email</span>
                    <input name="email" type="email" placeholder="max@example.com" />
                    {state.fieldErrors.email && (
                        <small style={{ color: "crimson" }}>{state.fieldErrors.email}</small>
                    )}
                </label>

                <label style={{ display: "grid", gap: 4 }}>
                    <span>Пароль</span>
                    <input name="password" type="password" placeholder="••••••" />
                    {state.fieldErrors.password && (
                        <small style={{ color: "crimson" }}>{state.fieldErrors.password}</small>
                    )}
                </label>

                {state.error && <p style={{ color: "crimson", margin: 0 }}>{state.error}</p>}

                <SubmitButton mode={mode} />
            </form>
        </section>
    );
}