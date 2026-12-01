"""
Builds the card co-occurrence model from tournament decklists.
Outputs (to ml/models/):
  - cooccurrence.parquet : long-format card-pair scores
  - card_stats.parquet   : per-card play rates + metadata
  - legal_cards.parquet  : the completion vocabulary (name-level legality, newest printing)
Run from ml/: python training/build_model.py
"""
import os
import pandas as pd
import numpy as np
from scipy.sparse import csr_matrix
from sqlalchemy import create_engine
from pathlib import Path

PW = os.environ.get("DB_PASSWORD", "dev_password_change_me")  # set DB_PASSWORD to match .env
ENGINE = create_engine(f"postgresql://deckbuilder:{PW}@localhost:5432/deckbuilder")
OUT = Path(__file__).resolve().parent.parent / "models"
OUT.mkdir(exist_ok=True)

LEGAL_MARKS = ("G", "H", "I", "J")    # keep in sync with CardsController.LegalMarks

# ---------- 1. Load ----------
decks = pd.read_sql('''
    SELECT "Id" AS deck_id, "Wins", "Losses"
    FROM "TournamentDecks"
''', ENGINE)

rows = pd.read_sql('''
    SELECT tdc."TournamentDeckId" AS deck_id, c."Name" AS name, tdc."Count" AS n
    FROM "TournamentDeckCards" tdc
    JOIN "Cards" c ON c."Id" = tdc."CardId"
    WHERE tdc."CardId" IS NOT NULL
''', ENGINE)

# Model at NAME level: printings of the same card are the same card.
rows = rows.groupby(["deck_id", "name"], as_index=False)["n"].sum()
print(f"{decks.shape[0]:,} decks, {rows.name.nunique():,} distinct card names")

# ---------- 2. Deck weights (win-rate, Laplace-smoothed) ----------
decks["games"] = decks.Wins + decks.Losses
decks["weight"] = (decks.Wins + 1) / (decks.games + 2)
weights = decks.set_index("deck_id")["weight"]

# ---------- 3. Sparse deck x card matrix (binary: card present in deck) ----------
deck_ids = rows.deck_id.unique()
names = np.sort(rows.name.unique())
deck_idx = {d: i for i, d in enumerate(deck_ids)}
name_idx = {n: i for i, n in enumerate(names)}

M = csr_matrix(
    (np.ones(len(rows)),
     (rows.deck_id.map(deck_idx), rows.name.map(name_idx))),
    shape=(len(deck_ids), len(names)))

w = weights.reindex(deck_ids).fillna(0.5).to_numpy()

# Weighted co-occurrence: C[a,b] = sum of deck weights where both cards appear
Mw = M.multiply(w[:, None]).tocsr()
C = (Mw.T @ M).toarray()                       # names x names, weighted counts
card_w = np.asarray(Mw.sum(axis=0)).ravel()    # weighted play count per card

# Conditional score: P(b | a) = C[a,b] / weight(a), with shrinkage toward 0
ALPHA = 3.0                                    # shrinkage: distrust rare pairs
cond = C / (card_w[:, None] + ALPHA)
np.fill_diagonal(cond, 0)

# ---------- 4. Export: long format, top-K per card (keeps file small) ----------
K = 60
top_pairs = []
for i, a in enumerate(names):
    top_j = np.argsort(cond[i])[::-1][:K]
    for j in top_j:
        if cond[i, j] > 0.01:
            top_pairs.append((a, names[j], float(cond[i, j])))
cooc = pd.DataFrame(top_pairs, columns=["card_a", "card_b", "score"])
cooc.to_parquet(OUT / "cooccurrence.parquet", index=False)

# ---------- 5. Per-card stats (typical copy count = the mode) ----------
stats = (rows.groupby("name")
         .agg(decks_in=("deck_id", "nunique"),
              typical_count=("n", lambda s: int(s.mode().iloc[0])))
         .reset_index())
stats["play_rate"] = stats.decks_in / len(deck_ids)
stats.to_parquet(OUT / "card_stats.parquet", index=False)

# ---------- 6. Legal vocabulary: name-level legality, newest printing wins ----------
legal = pd.read_sql(f'''
    SELECT DISTINCT ON ("Name") "Name" AS name, "Id" AS card_id,
           "Supertype" AS supertype, "Types" AS types, "ImageUrlSmall" AS image_url
    FROM "Cards"
    WHERE "RegulationMark" IN {LEGAL_MARKS}
    ORDER BY "Name", "ReleaseDate" DESC NULLS LAST
''', ENGINE)
legal.to_parquet(OUT / "legal_cards.parquet", index=False)

print(f"Wrote {len(cooc):,} pair scores, {len(stats):,} card stats, "
      f"{len(legal):,} legal cards -> {OUT}")

# ---------- 7. Smoke test ----------
SEED = "Chi-Yu"
print(f"\nTop companions of {SEED}:")
print(cooc[cooc.card_a == SEED].nlargest(12, "score")[["card_b", "score"]].to_string(index=False))