# PokeDeckBuilder

Building a Pokémon TCG deck from scratch is hard if you don't follow the competitive scene. This app lets you pick a few cards you like and fills in the rest of a 60-card deck based on what people are actually playing in tournaments.

It's a side project and still a work in progress.

<img width="480" height="500" alt="PokeDeckBuilder-demo" src="https://github.com/user-attachments/assets/7848aff5-ceb2-4472-b13a-0bad82cc0b89" />

## How it works

There are a few pieces:

- **Worker** (.NET): pulls every card from the Pokémon TCG API and tournament decklists from Limitless TCG, and stores them in Postgres.
- **ML service** (Python/FastAPI): takes your seed cards and completes the deck. The model is pretty simple: it looks at which cards show up together in tournament decks, weighting decks that won more, and picks the cards that best fit what you already have. If you pick an older card that isn't legal anymore, it swaps in the current version of that Pokémon (an old Charizard becomes Mega Charizard ex, for example). If it runs out of related cards, it fills the rest with the trainers that show up in almost every competitive deck.
- **API** (ASP.NET Core): sits between the frontend, the database and the ML service.
- **Web** (React + Vite): the frontend.

Right now the database has around 20k cards and 14.5k tournament decklists.

## Running it locally

You'll need Docker Desktop and Node. Make sure Docker Desktop is open before starting.

Copy `.env.example` to `.env`. Put whatever you want for `DB_PASSWORD`. The `POKEMONTCG_API_KEY` is optional, but you can get a free one at https://dev.pokemontcg.io and it helps with rate limits.

There are three ways to start it. Pick one, they all run the same thing.

### Option 1: the batch file (Windows)

Double-click `start-dev.bat`. It starts the backend in Docker, opens the frontend in a second window, and opens the site in your browser. Run `stop-dev.bat` when you're done.

### Option 2: Docker from the command line

```bash
docker compose up -d --build
cd web
npm install
npm run dev
```

Stop it with `docker compose down`, and Ctrl+C in the terminal running the frontend.

### Option 3: Visual Studio

This is the way to go if you want to debug the C# code.

1. Open `PokeDeckBuilder.slnx`.
2. Right-click **docker-compose** in Solution Explorer and choose **Set as Startup Project**.
3. Hit F5. This starts the API, worker, ML service and Postgres, with the debugger attached to the API and worker.
4. Visual Studio doesn't run the frontend, so in a terminal: `cd web`, `npm install`, `npm run dev`.

Stop with Shift+F5.

Don't run two of these at once. They use the same ports, so the second one will fail with a "port already in use" error. Run `docker compose down` first if you're switching.

### Once it's running

Go to http://localhost:5173. The first time you start it, the worker needs a few minutes to load cards into the database, so search might come back empty at first.

## API

Search cards (returns up to 100 matches, cards legal in Standard first):

```
GET /api/cards/search?q=pikachu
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
- Better ML seeding so decks come out more complete and playable: smarter energy counts, proper evolution lines, and leaning less on generic staples when the seed cards don't have much tournament data

## Credits

Card data comes from the [Pokémon TCG API](https://pokemontcg.io) and decklists from [Limitless TCG](https://play.limitlesstcg.com). This is a fan project and isn't affiliated with Nintendo, The Pokémon Company, Creatures or GAME FREAK.
