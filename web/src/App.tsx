import { useEffect, useState } from "react";
import "./App.css";

const API_BASE = import.meta.env.VITE_API_BASE ?? "http://localhost:5080";

type CardResult = {
    id: string;
    name: string;
    setId: string;
    rarity: string | null;
    supertype: string;
    imageUrl: string | null;
    inRotation: boolean;
    setName: string | null;
};

type DeckCard = {
    cardId: string;
    count: number;
    name: string | null;
    supertype: string | null;
    imageUrl: string | null;
    setId: string | null;
};

function CloudLayer({ seed, className }: { seed: number; className: string }) {
    const id = `cloud-noise-${seed}`;
    return (
        <svg
            className={`cloud-layer ${className}`}
            viewBox="0 0 1600 500"
            preserveAspectRatio="none"
            aria-hidden="true"
        >
            <defs>
                <filter id={id} x="-20%" y="-20%" width="140%" height="140%">
                    <feTurbulence
                        type="fractalNoise"
                        baseFrequency="0.004 0.010"
                        numOctaves="5"
                        seed={seed}
                    />
                    <feColorMatrix
                        type="matrix"
                        values="0 0 0 0 1
                    0 0 0 0 1
                    0 0 0 0 1
                    0 0 0 9 -4"
                    />
                    <feGaussianBlur stdDeviation="3" />
                </filter>
            </defs>
            <rect width="1600" height="500" filter={`url(#${id})`} />
        </svg>
    );
}

export default function App() {
    const [query, setQuery] = useState("");
    const [cards, setCards] = useState<CardResult[]>([]);
    const [loading, setLoading] = useState(false);
    const [error, setError] = useState<string | null>(null);
    const [selected, setSelected] = useState<CardResult[]>([]);
    const [deck, setDeck] = useState<DeckCard[] | null>(null);
    const [building, setBuilding] = useState(false);

    function toggleCard(card: CardResult) {
        setSelected((prev) => {
            if (prev.some((c) => c.id === card.id))
                return prev.filter((c) => c.id !== card.id);
            if (prev.length >= 5) return prev;   // cap reached
            return [...prev, card];
        });
    }

    async function buildDeck() {
        setBuilding(true);
        setError(null);
        try {
            const res = await fetch(`${API_BASE}/api/decks/generate`, {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({
                    seedCardIds: selected.map((c) => c.id),
                    format: "standard",
                }),
            });
            if (!res.ok) {
                const body = await res.json().catch(() => null);
                throw new Error(body?.message ?? `API returned ${res.status}`);
            }
            const data = await res.json();
            setDeck(data.cards);
            setCards([]);          // hide search results so the deck is the focus
            setQuery("");
        } catch (e) {
            setError(e instanceof Error ? e.message : "Deck build failed");
        } finally {
            setBuilding(false);
        }
    }

    useEffect(() => {
        if (query.trim().length < 2) { setCards([]); return; }

        const timer = setTimeout(async () => {
            setLoading(true);
            setError(null);
            try {
                const res = await fetch(
                    `${API_BASE}/api/cards/search?q=${encodeURIComponent(query)}&limit=100`
                );
                if (!res.ok) throw new Error(`API returned ${res.status}`);
                setCards(await res.json());
            } catch (e) {
                setError(e instanceof Error ? e.message : "Search failed");
            } finally {
                setLoading(false);
            }
        }, 300); // debounce: wait for typing to pause

        return () => clearTimeout(timer);
    }, [query]);

    return (
        <>
            <div className="clouds" aria-hidden="true">
                <CloudLayer seed={7} className="sky-a" />
                <CloudLayer seed={23} className="sky-b" />
                <CloudLayer seed={41} className="sky-c" />
            </div>


            <div className="app">
                <h1>Poke Deck Builder</h1>
                <input
                    className="search"
                    placeholder="Search cards… (e.g. charizard)"
                    value={query}
                    onChange={(e) => setQuery(e.target.value)}
                    autoFocus
                />
                {loading && <p className="status">Searching…</p>}
                {error && <p className="status error">{error}</p>}

                {selected.length > 0 && (
                    <div className="tray">
                        {selected.map((c) => (
                            <img
                                key={c.id}
                                src={c.imageUrl ?? undefined}
                                alt={c.name}
                                title={`${c.name} — click to remove`}
                                onClick={() => toggleCard(c)}
                            />
                        ))}
                        <button
                            className="build"
                            disabled={building || selected.length < 1}
                            onClick={buildDeck}
                        >
                            {building ? "Building…" : `Build deck (${selected.length}/5 cards)`}
                        </button>
                    </div>
                )}
                {deck && (
                    <div className="deck">
                        <h2>Your deck ({deck.reduce((n, c) => n + c.count, 0)} cards)</h2>
                        <div className="grid">
                            {deck.map((c) => (
                                <div key={c.cardId} className="card deck-card">
                                    {c.imageUrl
                                        ? <img src={c.imageUrl} alt={c.name ?? c.cardId} loading="lazy" />
                                        : <div className="no-image">{c.name ?? c.cardId}</div>}
                                    <span className="count-badge">×{c.count}</span>
                                    <span className="card-name">{c.name ?? c.cardId}</span>
                                </div>
                            ))}
                        </div>
                    </div>
                )}

                <div className="grid">
                    {cards.map((c) => (
                        <div
                            key={c.id}
                            className={`card ${selected.some(s => s.id === c.id) ? "card-selected" : ""} ${c.inRotation ? "card-rotation" : ""}`}
                            onClick={() => toggleCard(c)}
                        >
                            {c.imageUrl
                                ? <img src={c.imageUrl} alt={c.name} loading="lazy" />
                                : <div className="no-image">{c.name}</div>}
                            <span className="card-name">{c.name}</span>
                            <span className="card-set">{c.setName}</span>
                        </div>
                    ))}
                </div>

                
            </div>
        </>
    );
}