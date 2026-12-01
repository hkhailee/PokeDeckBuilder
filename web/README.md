# PokeDeckBuilder web

The frontend for PokeDeckBuilder, built with React, TypeScript and Vite.

It's a single page (`src/App.tsx`): search for cards, pick up to 5 as seeds, and hit **Build deck** to get a 60-card list back from the API.

## Running it

The backend needs to be running first (see the main README). Then:

```bash
npm install
npm run dev
```

It runs at http://localhost:5173 and talks to the API at `http://localhost:5080`. To point it somewhere else, set `VITE_API_BASE` in a `web/.env.local` file:

```
VITE_API_BASE=http://localhost:5080
```

## Other scripts

- `npm run build`: production build into `dist/`
- `npm run preview`: serve the production build locally
- `npm run lint`: run ESLint
