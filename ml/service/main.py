from pathlib import Path
import pandas as pd
from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, ConfigDict
from pydantic.alias_generators import to_camel

app = FastAPI(title="DeckBuilder ML Service")

MODELS = Path(__file__).resolve().parent.parent / "models"
MODEL_VERSION = "cooc-1.0"

# ---------- model artifacts, loaded once at startup ----------
cooc = pd.read_parquet(MODELS / "cooccurrence.parquet")
stats = pd.read_parquet(MODELS / "card_stats.parquet").set_index("name")
legal = pd.read_parquet(MODELS / "legal_cards.parquet").set_index("name")

# score lookup: {card_a: {card_b: score}}
SCORES: dict[str, dict[str, float]] = {
    a: dict(zip(g.card_b, g.score)) for a, g in cooc.groupby("card_a")
}
# id -> name for resolving incoming seeds
ID_TO_NAME = {row.card_id: name for name, row in legal.iterrows()}

# most played non-energy cards, used to fill out decks when co-occurrence runs dry
STAPLES = [n for n in stats.sort_values("play_rate", ascending=False).index
           if n in legal.index and "Energy" not in str(legal.loc[n, "supertype"])]

BASIC_ENERGY = {
    "Grass": "Basic Grass Energy", "Fire": "Basic Fire Energy",
    "Water": "Basic Water Energy", "Lightning": "Basic Lightning Energy",
    "Psychic": "Basic Psychic Energy", "Fighting": "Basic Fighting Energy",
    "Darkness": "Basic Darkness Energy", "Metal": "Basic Metal Energy",
}

# Scarlet & Violet Energy set printings, for basic energies missing from the legal list
ENERGY_FALLBACK_IDS = {
    "Basic Grass Energy": "sve-1", "Basic Fire Energy": "sve-2",
    "Basic Water Energy": "sve-3", "Basic Lightning Energy": "sve-4",
    "Basic Psychic Energy": "sve-5", "Basic Fighting Energy": "sve-6",
    "Basic Darkness Energy": "sve-7", "Basic Metal Energy": "sve-8",
}

class CamelModel(BaseModel):
    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True)

class DeckRequest(CamelModel):
    seed_card_ids: list[str]
    seed_names: list[str] = []         # same order as seed_card_ids; lets old printings match by name
    format: str = "standard"

class DeckCard(CamelModel):
    card_id: str
    count: int
    name: str | None = None
    image_url: str | None = None

class DeckResponse(CamelModel):
    cards: list[DeckCard]
    model_version: str

@app.get("/health")
def health():
    return {"status": "ok", "model": MODEL_VERSION, "cards_known": len(SCORES)}

@app.post("/complete-deck", response_model=DeckResponse, response_model_by_alias=True)
def complete_deck(req: DeckRequest):
    # 1. Resolve seeds to Standard-legal card names
    deck: dict[str, int] = {}          # name -> count
    for i, cid in enumerate(req.seed_card_ids):
        seed_name = req.seed_names[i] if i < len(req.seed_names) else None
        name = resolve_seed(cid, seed_name)
        if name is not None:
            deck[name] = typical(name)

    seed_names = list(deck)            # remembered for energy typing

    if not deck:
        raise HTTPException(
            status_code=422,
            detail="None of those cards are legal in Standard right now. "
                   "Try cards marked as in rotation.")

    TARGET_NONENERGY = 47              # leave ~13 slots for basic energy
    # 2. Greedy completion
    while total(deck) < TARGET_NONENERGY:
        best_name, best_score = None, 0.0
        for name, partners in candidate_scores(deck):
            if name in deck or name not in legal.index:
                continue
            if best_name is None or partners > best_score:
                best_name, best_score = name, partners
        if best_name is None:
            break                      # no scored candidates left
        deck[best_name] = min(typical(best_name), TARGET_NONENERGY - total(deck))

    # 2b. If the seeds had little tournament data, fill with the most played staples
    for name in STAPLES:
        if total(deck) >= TARGET_NONENERGY:
            break
        if name not in deck:
            deck[name] = min(typical(name), TARGET_NONENERGY - total(deck))

    # 3. Energy top-up by the deck's Pokémon type profile
    energy_needed = 60 - total(deck)
    if energy_needed > 0:
        typing = {n: deck[n] for n in seed_names}
        for etype, count in energy_split(typing, energy_needed):
            deck[BASIC_ENERGY[etype]] = deck.get(BASIC_ENERGY[etype], 0) + count

    # 4. Names -> current printings
    cards = []
    for name, count in deck.items():
        if name in legal.index:
            row = legal.loc[name]
            cards.append(DeckCard(card_id=row.card_id, count=count,
                                  name=name, image_url=row.image_url))
        elif name in ENERGY_FALLBACK_IDS:
            cid = ENERGY_FALLBACK_IDS[name]
            set_id, num = cid.split("-")
            cards.append(DeckCard(card_id=cid, count=count, name=name,
                                  image_url=f"https://images.pokemontcg.io/{set_id}/{num}.png"))
        else:
            cards.append(DeckCard(card_id=f"unknown-{name}", count=count, name=name))
    return DeckResponse(cards=cards, model_version=MODEL_VERSION)

# ---------- helpers ----------
def resolve_seed(card_id: str, seed_name: str | None) -> str | None:
    """Map a seed card to a legal card name.
    Order: exact id, then the same name if it's played in tournaments, then a played
    variant of that Pokemon (Charizard -> Mega Charizard X ex), then any legal match."""
    if card_id in ID_TO_NAME and ID_TO_NAME[card_id] in SCORES:
        return ID_TO_NAME[card_id]
    name = seed_name or ID_TO_NAME.get(card_id)
    if not name:
        return None
    if name in SCORES:
        return name
    words = f" {name} "
    variants = [n for n in legal.index if words in f" {n} "]
    played = [n for n in variants if n in SCORES]
    if played:
        return max(played, key=lambda n: stats.loc[n, "play_rate"] if n in stats.index else 0.0)
    if name in legal.index:
        return name
    return variants[0] if variants else None

def typical(name: str) -> int:
    if name in stats.index:
        return int(min(4, max(1, stats.loc[name, "typical_count"])))
    return 4

def total(deck: dict[str, int]) -> int:
    return sum(deck.values())

def candidate_scores(deck: dict[str, int]):
    """Aggregate co-occurrence score of every candidate against the current deck."""
    agg: dict[str, float] = {}
    for member in deck:
        for cand, s in SCORES.get(member, {}).items():
            agg[cand] = agg.get(cand, 0.0) + s
    return agg.items()

def energy_split(deck: dict[str, int], needed: int):
    """Distribute basic energy proportionally to the deck's Pokémon types."""
    type_counts: dict[str, int] = {}
    for name, count in deck.items():
        if name in legal.index and legal.loc[name, "supertype"] == "Pokémon":
            types = legal.loc[name, "types"]
            if types:
                for t in str(types).split(","):
                    if t in BASIC_ENERGY:
                        type_counts[t] = type_counts.get(t, 0) + count
    if not type_counts:
        return [("Fire", needed)]      # arbitrary fallback
    total_t = sum(type_counts.values())
    split, assigned = [], 0
    items = sorted(type_counts.items(), key=lambda kv: -kv[1])
    for i, (t, c) in enumerate(items):
        n = needed - assigned if i == len(items) - 1 else round(needed * c / total_t)
        if n > 0:
            split.append((t, n))
            assigned += n
    return split