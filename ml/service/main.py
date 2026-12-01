from pathlib import Path
import pandas as pd
from fastapi import FastAPI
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

BASIC_ENERGY = {
    "Grass": "Basic Grass Energy", "Fire": "Basic Fire Energy",
    "Water": "Basic Water Energy", "Lightning": "Basic Lightning Energy",
    "Psychic": "Basic Psychic Energy", "Fighting": "Basic Fighting Energy",
    "Darkness": "Basic Darkness Energy", "Metal": "Basic Metal Energy",
}

class CamelModel(BaseModel):
    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True)

class DeckRequest(CamelModel):
    seed_card_ids: list[str]
    format: str = "standard"

class DeckCard(CamelModel):
    card_id: str
    count: int

class DeckResponse(CamelModel):
    cards: list[DeckCard]
    model_version: str

@app.get("/health")
def health():
    return {"status": "ok", "model": MODEL_VERSION, "cards_known": len(SCORES)}

@app.post("/complete-deck", response_model=DeckResponse, response_model_by_alias=True)
def complete_deck(req: DeckRequest):
    # 1. Resolve seed ids -> names (unknown ids are kept by raw id, count 4)
    deck: dict[str, int] = {}          # name -> count
    for cid in req.seed_card_ids:
        name = ID_TO_NAME.get(cid)
        if name is None:
            # seed is an older printing: try matching by suffix-less lookup later; for now skip scoring
            continue
        deck[name] = typical(name)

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

    # 3. Energy top-up by the deck's Pokémon type profile
    energy_needed = 60 - total(deck)
    if energy_needed > 0:
        for etype, count in energy_split(deck, energy_needed):
            deck[BASIC_ENERGY[etype]] = deck.get(BASIC_ENERGY[etype], 0) + count

    # 4. Names -> current printings
    cards = []
    for name, count in deck.items():
        cid = legal.loc[name, "card_id"] if name in legal.index else f"unknown-{name}"
        cards.append(DeckCard(card_id=cid, count=count))
    return DeckResponse(cards=cards, model_version=MODEL_VERSION)

# ---------- helpers ----------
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