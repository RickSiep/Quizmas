# Copilot Instructions – Quizmas

## Project overview

Quizmas is a small, Christmas-themed, real-time multiplayer quiz web application.

The application is inspired by Jackbox-style party games, but uses general-knowledge multiple-choice questions.

The primary goal is to create a simple, functional MVP that works well on desktop and mobile devices.

## Technology stack

- .NET 10
- Blazor WebAssembly for the frontend
- ASP.NET Core for the backend
- SignalR for real-time communication
- C# for application logic
- JSON files for question storage
- In-memory storage for active lobbies and game state
- Plain CSS for styling

The application is hosted on Render.

The frontend should be deployable as a static website (a Render Static Site, with a rewrite of `/*` to `/index.html`).

The backend is hosted separately as a Render Web Service running ASP.NET Core. It must read its port from the `PORT` environment variable and allow CORS from the frontend origin via configuration.

## General development guidelines

- Keep the implementation simple and understandable.
- Prefer straightforward C# and Blazor solutions.
- Avoid unnecessary abstractions and overengineering.
- Do not introduce Entity Framework, a database, CQRS, MediatR, event sourcing, or repository patterns.
- Do not create abstractions for every class.
- Keep UI components separate from game logic.
- Keep the server authoritative for all game state.
- Use the Shared project for DTOs, enums, and shared contracts only.
- Do not duplicate server-side game rules in the client.
- Use dependency injection where it makes sense.
- Use asynchronous methods for network operations.
- Handle connection errors and invalid user input gracefully.
- Avoid unnecessary JavaScript. Prefer Blazor and C# unless JavaScript is genuinely needed.
- Keep the UI responsive and mobile-first.

## Copilot workflow

Work incrementally. Do not attempt to implement the entire application in one step.

Before implementing a phase:

1. Inspect the existing solution and relevant files.
2. Read `docs/IMPLEMENTATION_PLAN.md`.
3. Read `docs/GAME_RULES.md`.
4. Explain briefly what you intend to change.
5. Identify any important assumptions or ambiguities.

After implementing a phase:

1. Build the solution.
2. Fix compilation errors.
3. Run relevant tests.
4. Summarize the changes.
5. Mention anything that remains unfinished.

Wait for approval before moving to the next major phase.

## Important implementation rules

### Server authority

The server is the single source of truth for:

- Active lobbies.
- Players and their identities.
- Game state.
- Current question.
- Answer validation.
- Timer expiration.
- Scoring.
- Winner selection.
- Game progression.

Never trust the client to determine whether an answer is correct or whether a player should receive points.

### SignalR

Use SignalR for real-time communication between players.

Use clearly named hub methods and event names.

Avoid sending unnecessary data to clients.

### State management

Keep the implementation as simple as possible.

Use in-memory state for the MVP. There is no need for database persistence.

### Code quality

- Use clear and descriptive names.
- Keep methods reasonably small.
- Avoid unnecessary comments that merely describe obvious code.
- Add comments for non-obvious game rules or timing behavior.
- Handle expected errors explicitly.
- Avoid silently swallowing exceptions.

### Testing

Add tests for important game rules and server-side behavior.

Prioritize tests for:
- Lobby creation and joining.
- Host permissions.
- Answer validation.
- Duplicate answers.
- Simultaneous correct answers.
- Scoring.
- Timer expiration.
- Winner delay.
- Game completion.

Do not add a large testing framework or unnecessary infrastructure.

## Scope protection

The following features are explicitly out of scope for the MVP:

- User accounts and authentication.
- Database persistence.
- Custom question creation.
- Chat functionality.
- Spectator mode.
- Multiple game modes.
- Categories and difficulty selection.
- Complex animations.
- PWA/offline functionality.
- Admin dashboard.
- Analytics.

Do not implement these features unless explicitly requested.

## Decision-making

If an implementation decision is unclear and could significantly affect the architecture or gameplay, ask before proceeding.

For smaller implementation details, choose the simplest reasonable solution and explain the choice.