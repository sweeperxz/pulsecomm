import { useCallback, useEffect, useState } from "react";
import { z } from "zod";
import { AuthForm } from "./features/auth/AuthForm";
import type { AuthResponse } from "./features/auth/schemas";
import { ChannelChat } from "./features/chat/ChannelChat";

const API_BASE_URL = import.meta.env.VITE_API_URL ?? "http://localhost:5209";

const CurrentUserSchema = z.object({
    id: z.string().uuid(),
    username: z.string(),
    email: z.string().email(),
});

const ServerSchema = z.object({
    id: z.string().uuid(),
    name: z.string(),
    role: z.number(),
});

const ChannelSchema = z.object({
    id: z.string().uuid(),
    serverId: z.string().uuid(),
    name: z.string(),
    type: z.number(),
});

type CurrentUser = z.infer<typeof CurrentUserSchema>;
type ServerItem = z.infer<typeof ServerSchema>;
type ChannelItem = z.infer<typeof ChannelSchema>;

export function App() {
    const [token, setToken] = useState<string | null>(() =>
        localStorage.getItem("pulsecomm_token")
    );
    const [currentUser, setCurrentUser] = useState<CurrentUser | null>(null);
    const [servers, setServers] = useState<ServerItem[]>([]);
    const [selectedServerId, setSelectedServerId] = useState<string | null>(null);
    const [channels, setChannels] = useState<ChannelItem[]>([]);
    const [selectedChannelId, setSelectedChannelId] = useState<string | null>(null);
    const [newServerName, setNewServerName] = useState("");
    const [newChannelName, setNewChannelName] = useState("");
    const [statusMessage, setStatusMessage] = useState<string | null>(null);

    const loadServers = useCallback(async (authToken: string) => {
        const res = await fetch(`${API_BASE_URL}/api/servers`, {
            headers: { Authorization: `Bearer ${authToken}` },
        });
        if (!res.ok) return;

        const raw: unknown = await res.json();
        const parsed = z.array(ServerSchema).parse(raw);
        setServers(parsed);

        setSelectedServerId((prev) => {
            if (prev && parsed.some((s) => s.id === prev)) return prev;
            return parsed[0]?.id ?? null;
        });
    }, []);

    const loadChannels = useCallback(async (authToken: string, serverId: string) => {
        const res = await fetch(`${API_BASE_URL}/api/servers/${serverId}/channels`, {
            headers: { Authorization: `Bearer ${authToken}` },
        });
        if (!res.ok) return;

        const raw: unknown = await res.json();
        const parsed = z.array(ChannelSchema).parse(raw);
        setChannels(parsed);

        setSelectedChannelId((prev) => {
            if (prev && parsed.some((c) => c.id === prev)) return prev;
            return parsed[0]?.id ?? null;
        });
    }, []);

    useEffect(() => {
        if (!token) {
            setCurrentUser(null);
            setServers([]);
            setSelectedServerId(null);
            setChannels([]);
            setSelectedChannelId(null);
            return;
        }

        let active = true;

        fetch(`${API_BASE_URL}/api/auth/me`, {
            headers: { Authorization: `Bearer ${token}` },
        })
            .then(async (res) => {
                if (!active) return;
                if (!res.ok) {
                    localStorage.removeItem("pulsecomm_token");
                    setToken(null);
                    return;
                }
                const rawUser: unknown = await res.json();
                const me = CurrentUserSchema.parse(rawUser);
                setCurrentUser(me);
                await loadServers(token);
            })
            .catch(() => {
                if (active) setStatusMessage("Ошибка при проверке сессии.");
            });

        return () => {
            active = false;
        };
    }, [token, loadServers]);

    useEffect(() => {
        if (token && selectedServerId) {
            void loadChannels(token, selectedServerId);
        } else {
            setChannels([]);
            setSelectedChannelId(null);
        }
    }, [token, selectedServerId, loadChannels]);

    async function handleCreateServer(e: React.FormEvent) {
        e.preventDefault();
        if (!token || !newServerName.trim()) return;

        const res = await fetch(`${API_BASE_URL}/api/servers`, {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
                Authorization: `Bearer ${token}`,
            },
            body: JSON.stringify({ name: newServerName }),
        });

        if (res.ok) {
            const created = ServerSchema.parse(await res.json());
            setNewServerName("");
            await loadServers(token);
            setSelectedServerId(created.id);
            setStatusMessage(`Сервер "${created.name}" создан.`);
        }
    }

    async function handleCreateChannel(e: React.FormEvent) {
        e.preventDefault();
        if (!token || !selectedServerId || !newChannelName.trim()) return;

        const res = await fetch(`${API_BASE_URL}/api/servers/${selectedServerId}/channels`, {
            method: "POST",
            headers: {
                "Content-Type": "application/json",
                Authorization: `Bearer ${token}`,
            },
            body: JSON.stringify({ name: newChannelName, type: 0 }),
        });

        if (res.ok) {
            const created = ChannelSchema.parse(await res.json());
            setNewChannelName("");
            await loadChannels(token, selectedServerId);
            setSelectedChannelId(created.id);
            setStatusMessage(`Канал #${created.name} создан.`);
        }
    }

    function handleAuthenticated(auth: AuthResponse) {
        setToken(auth.token);
        setCurrentUser({
            id: auth.userId,
            username: auth.username,
            email: auth.email,
        });
        setStatusMessage(null);
    }

    function handleLogout() {
        localStorage.removeItem("pulsecomm_token");
        setToken(null);
        setSelectedServerId(null);
        setSelectedChannelId(null);
        setStatusMessage(null);
    }

    const selectedChannel = channels.find((c) => c.id === selectedChannelId) ?? null;

    return (
        <main style={{ fontFamily: "system-ui, sans-serif", padding: "2rem", maxWidth: 960 }}>
            <h1>PulseComm — Этап 3</h1>
            {statusMessage && <p style={{ color: "seagreen" }}>{statusMessage}</p>}

            {!token ? (
                <AuthForm onAuthenticated={handleAuthenticated} />
            ) : (
                <div>
                    <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                        <p>
                            Вошёл как: <strong>{currentUser?.username ?? "..."}</strong> ({currentUser?.email})
                        </p>
                        <button type="button" onClick={handleLogout}>
                            Выйти
                        </button>
                    </div>

                    <div
                        style={{
                            display: "grid",
                            gridTemplateColumns: "260px 260px 1fr",
                            gap: 20,
                            marginTop: 16,
                            alignItems: "start",
                        }}
                    >
                        <section>
                            <h2>Серверы</h2>
                            <form onSubmit={handleCreateServer} style={{ display: "flex", gap: 8, marginBottom: 12 }}>
                                <input
                                    value={newServerName}
                                    onChange={(e) => setNewServerName(e.target.value)}
                                    placeholder="Новый сервер"
                                />
                                <button type="submit">Создать</button>
                            </form>
                            <ul style={{ listStyle: "none", padding: 0, margin: 0, display: "grid", gap: 6 }}>
                                {servers.map((s) => (
                                    <li key={s.id}>
                                        <button
                                            type="button"
                                            onClick={() => setSelectedServerId(s.id)}
                                            style={{
                                                width: "100%",
                                                textAlign: "left",
                                                fontWeight: s.id === selectedServerId ? "bold" : "normal",
                                            }}
                                        >
                                            {s.name}
                                        </button>
                                    </li>
                                ))}
                            </ul>
                        </section>

                        <section>
                            <h2>Каналы</h2>
                            {selectedServerId ? (
                                <>
                                    <form
                                        onSubmit={handleCreateChannel}
                                        style={{ display: "flex", gap: 8, marginBottom: 12 }}
                                    >
                                        <input
                                            value={newChannelName}
                                            onChange={(e) => setNewChannelName(e.target.value)}
                                            placeholder="Новый канал"
                                        />
                                        <button type="submit">Добавить</button>
                                    </form>
                                    <ul style={{ listStyle: "none", padding: 0, margin: 0, display: "grid", gap: 6 }}>
                                        {channels.map((c) => (
                                            <li key={c.id}>
                                                <button
                                                    type="button"
                                                    onClick={() => setSelectedChannelId(c.id)}
                                                    style={{
                                                        width: "100%",
                                                        textAlign: "left",
                                                        fontWeight: c.id === selectedChannelId ? "bold" : "normal",
                                                    }}
                                                >
                                                    #{c.name}
                                                </button>
                                            </li>
                                        ))}
                                    </ul>
                                </>
                            ) : (
                                <p>Выберите сервер слева.</p>
                            )}
                        </section>

                        <section>
                            {selectedChannel && currentUser ? (
                                <ChannelChat
                                    channelId={selectedChannel.id}
                                    channelName={selectedChannel.name}
                                    token={token}
                                    currentUser={{ id: currentUser.id, username: currentUser.username }}
                                />
                            ) : (
                                <p>Выберите канал, чтобы открыть чат.</p>
                            )}
                        </section>
                    </div>
                </div>
            )}
        </main>
    );
}

export default App;