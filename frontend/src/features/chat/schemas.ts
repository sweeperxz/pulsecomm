import { z } from "zod";

export const MessageSchema = z.object({
    id: z.string(),
    channelId: z.string().uuid(),
    authorId: z.string().uuid(),
    authorUsername: z.string(),
    content: z.string().min(1).max(2000),
    createdAtUtc: z.string(),
});

export type MessageItem = z.infer<typeof MessageSchema> & {
    pending?: boolean;
};

export const SendMessageSchema = z.object({
    content: z
        .string()
        .trim()
        .min(1, "Введите текст сообщения")
        .max(2000, "Максимум 2000 символов"),
});