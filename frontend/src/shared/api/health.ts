import { z } from "zod";

export const HealthResponseSchema = z.object({
    status: z.enum(["Healthy", "Degraded"]),
    timestampUtc: z.string(),
    services: z.object({
        postgres: z.boolean(),
        redis: z.boolean(),
        rabbitmq: z.boolean(),
    }),
});

export type HealthResponse = z.infer<typeof HealthResponseSchema>;

const API_BASE_URL = import.meta.env.VITE_API_URL ?? "http://localhost:5209";

export async function fetchHealth(): Promise<HealthResponse> {
    const response = await fetch(`${API_BASE_URL}/api/health`, {
        credentials: "include",
    });

    if (!response.ok) {
        throw new Error(`API returned status ${response.status}`);
    }

    const rawData: unknown = await response.json();
    return HealthResponseSchema.parse(rawData);
}