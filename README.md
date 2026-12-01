# PokeDeckBuilder

Building a Pokémon TCG deck from scratch is hard if you don't follow the competitive scene. This app lets you pick a few cards you like and fills in the rest of a 60-card deck based on what people are actually playing in tournaments.

It's a side project and still a work in progress.

https://github.com/user-attachments/assets/3c55ee13-6d33-42e1-a3b7-381b7b6e2302

## How it works

There are a few pieces:

- **Worker** (.NET): pulls every card from the Pokémon TCG API and tournament decklists from Limitless TCG, and stores them in Postgres.
- **ML service** (Python/FastAPI): takes your seed cards and completes the deck. The model is pretty simple: it looks at which cards show up together in tournament decks, weighting decks that won more, and picks the cards that best fit what you already have.
- **API** (ASP.NET Core): sits between the frontend, the database and the ML service.
- **Web** (React + Vite): the frontend.

Right now the database has around 20k cards and 14.5k tournament decklists.

## Running it locally

You'll need Docker Desktop and Node.

Copy `.env.example` to `.env`. Put whatever you want for `DB_PASSWORD`. The `POKEMONTCG_API_KEY` is optional, but you can get a free one at https://dev.pokemontcg.io and it helps with rate limits.

On Windows, just run `start-dev.bat`. Otherwise:

```bash
docker compose up -d --build
cd web
npm install
npm run dev
```

Then go to http://localhost:5173. The first time you start it, the worker needs a few minutes to load cards into the database, so search might come back empty at first.

To shut it down, run `stop-dev.bat` or `docker compose down`.

## API

Search cards:

```
GET /api/cards/search?q=pikachu&limit=24
```

Generate a deck:

```
POST /api/decks/generate
{
  "seedCardIds": ["sv3-125", "sv3-164", "sv1-191"],
  "format": "standard"
}
```

The API runs on port 5080.

## Retraining the model

The trained model is just three parquet files in `ml/models/`, so you don't need to retrain to run the app. If you want to rebuild it after pulling new decklists, start the stack so Postgres is running, then:

```bash
cd ml
pip install -r training/requirements_train.txt
DB_PASSWORD=<your password from .env> python training/build_model.py
docker compose restart ml-service
```

`ml/training/explore.ipynb` has my exploration from before I wrote the training script.

## What's next

- A simpler mode for beginners where you pick a Pokémon and get a deck you can actually build
- Card prices from TCGplayer
- Better handling when the seed card is an older printing

## Credits

Card data comes from the [Pokémon TCG API](https://pokemontcg.io) and decklists from [Limitless TCG](https://play.limitlesstcg.com). This is a fan project and isn't affiliated with Nintendo, The Pokémon Company, Creatures or GAME FREAK.
