import { useActionState, useEffect, useOptimistic, useState } from "react";
import { z } from "zod";
import { MessageSchema, SendMessageSchema, type MessageItem } from "./schemas.ts";

const API_BASE_URL = import.meta.env.VITE_API_URL ?? "http://localhost:5209";

type ChatFormState = {
    error: string | null;
};

const initialFormState: ChatFormState = {
    error: null,
};

type Props = {
    channelId: string;
    channelName: string;
    token: string;
    currentUser: { id: string; username: string };
};

export function ChannelChat({ channelId, channelName, token, currentUser }: Props) {
    const [messages, setMessages] = useState<MessageItem[]>([]);
    const [loading, setLoading] = useState(false);

    const [optimisticMessages, addOptimisticMessage] = useOptimistic<
        MessageItem[],
        MessageItem
    >(messages, (state, newMsg) => [...state, newMsg]);

    async function loadMessages(targetChannelId: string, before?: string) {
        setLoading(true);
        try {
            const params = new URLSearchParams({ limit: "30" });
            if (before) params.set("before", before);

            const res = await fetch(
                `${API_BASE_URL}/api/channels/${targetChannelId}/messages?${params.toString()}`,
                {
                    headers: { Authorization: `Bearer ${token}` },
                }
            );
            if (!res.ok) return;

            const raw: unknown = await res.json();
            const parsed = z.array(MessageSchema).parse(raw);

            if (before) {
                setMessages((prev) => [...parsed, ...prev]);
            } else {
                setMessages(parsed);
            }
        } finally {
            setLoading(false);
        }
    }

    useEffect(() => {
        void loadMessages(channelId);
    }, [channelId, token]);

    async function sendAction(
        _prevState: ChatFormState,
        formData: FormData
    ): Promise<ChatFormState> {
        const rawContent = formData.get("content")?.toString() ?? "";
        const parsedInput = SendMessageSchema.safeParse({ content: rawContent });

        if (!parsedInput.success) {
            return {
                error: parsedInput.error.issues[0]?.message ?? "Некорректное сообщение",
            };
        }

        const tempId = `temp-${crypto.randomUUID()}`;
        const optimisticItem: MessageItem = {
            id: tempId,
            channelId,
            authorId: currentUser.id,
            authorUsername: currentUser.username,
            content: parsedInput.data.content,
            createdAtUtc: new Date().toISOString(),
            pending: true,
        };

        addOptimisticMessage(optimisticItem);

        try {
            const res = await fetch(`${API_BASE_URL}/api/channels/${channelId}/messages`, {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    Authorization: `Bearer ${token}`,
                },
                body: JSON.stringify({ content: parsedInput.data.content }),
            });

            if (!res.ok) {
                return { error: `Не удалось отправить сообщение (${res.status}).` };
            }

            const json: unknown = await res.json();
            const saved = MessageSchema.parse(json);
            setMessages((prev) => [...prev, saved]);
            return initialFormState;
        } catch {
            return { error: "Ошибка сети при отправке сообщения." };
        }
    }

    const [formState, formAction] = useActionState(sendAction, initialFormState);

    const oldestTimestamp = messages[0]?.createdAtUtc;

    return (
        <section style={{ border: "1px solid #444", borderRadius: 8, padding: 16 }}>
            <h3>#{channelName}</h3>

            {oldestTimestamp && (
                <button
                    type="button"
                    onClick={() => void loadMessages(channelId, oldestTimestamp)}
                    disabled={loading}
                    style={{ marginBottom: 12 }}
                >
                    {loading ? "Загрузка..." : "Загрузить более ранние"}
                </button>
            )}

            <div
                style={{
                    maxHeight: 320,
                    overflowY: "auto",
                    display: "grid",
                    gap: 8,
                    marginBottom: 12,
                }}
            >
                {optimisticMessages.length === 0 && !loading && (
                    <p style={{ opacity: 0.7 }}>Сообщений пока нет. Напишите первым.</p>
                )}

                {optimisticMessages.map((msg) => (
                    <div
                        key={msg.id}
                        style={{
                            opacity: msg.pending ? 0.6 : 1,
                            padding: "6px 10px",
                            borderRadius: 6,
                            background: "rgba(255,255,255,0.04)",
                        }}
                    >
                        <strong>{msg.authorUsername}</strong>{" "}
                        <small style={{ opacity: 0.6 }}>
                            {new Date(msg.createdAtUtc).toLocaleTimeString()}
                            {msg.pending ? " • отправляется..." : ""}
                        </small>
                        <div>{msg.content}</div>
                    </div>
                ))}
            </div>

            <form action={formAction} style={{ display: "flex", gap: 8 }}>
                <input
                    name="content"
                    type="text"
                    placeholder={`Написать в #${channelName}...`}
                    style={{ flex: 1 }}
                />
                <button type="submit">Отправить</button>
            </form>

            {formState.error && (
                <p style={{ color: "crimson", marginTop: 8, marginBottom: 0 }}>{formState.error}</p>
            )}
        </section>
    );
}