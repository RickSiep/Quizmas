# Quizmas – Implementation Plan

## 1. Project goal

Build a simple, Christmas-themed multiplayer quiz application.

Players join a lobby using a four-digit code. The host starts the game, and players answer multiple-choice questions in real time.

The first player to answer correctly earns one point. The game continues until the host ends it.

The application should be mobile-first and easy to use.

## 2. Architecture

Use three projects:

```text
Quizmas/
├── Quizmas.Client/
├── Quizmas.Server/
├── Quizmas.Shared/
├── docs/
└── Quizmas.sln
```

### Quizmas.Client

Blazor WebAssembly frontend.

Responsibilities:
- Render all pages and components.
- Handle user interaction.
- Connect to the backend using SignalR.
- Display lobby and game state.
- Display timers and scores.
- Handle navigation.

The client must not make decisions about scoring or answer correctness.

### Quizmas.Server

ASP.NET Core backend.

Responsibilities:
- Manage active lobbies.
- Manage players.
- Handle SignalR connections.
- Validate answers.
- Manage game state.
- Run question timers.
- Calculate scores.
- Control game progression.
- Broadcast updates to connected players.

### Quizmas.Shared

Contains shared contracts only.

Examples:
- DTOs.
- Enums.
- Request and response models.
- SignalR event payloads.

Do not put application logic or game rules in this project.

## 3. Hosting

The frontend should be deployable as a static Blazor WebAssembly application as a Render Static Site (with a rewrite rule `/*` → `/index.html` so client-side routes work on refresh).

The backend will be hosted separately as a single ASP.NET Core application with SignalR support, on a Render web service (initially the free tier). The server must listen on the port from the `PORT` environment variable and read allowed CORS origins from configuration. Free services can sleep or restart; active in-memory games will be lost on restart.

The client should obtain the backend URL from configuration.

Use a query parameter for lobby invitations:

```text
https://example.com/?code=4821
```

This avoids relying on server-side URL rewriting for deep routes on static hosting.

## 4. Project structure

Suggested starting structure:

```text
Quizmas/
├── .github/
│   └── copilot-instructions.md
├── docs/
│   ├── IMPLEMENTATION_PLAN.md
│   └── GAME_RULES.md
├── Quizmas.Client/
│   ├── Pages/
│   │   ├── Home.razor
│   │   ├── CreateLobby.razor
│   │   ├── JoinLobby.razor
│   │   ├── Lobby.razor
│   │   ├── Game.razor
│   │   └── Results.razor
│   ├── Components/
│   │   ├── AnswerButton.razor
│   │   ├── PlayerList.razor
│   │   ├── PlayerScore.razor
│   │   ├── CountdownTimer.razor
│   │   ├── QuestionCard.razor
│   │   └── LoadingScreen.razor
│   ├── Services/
│   │   └── GameConnectionService.cs
│   ├── wwwroot/
│   │   ├── css/
│   │   └── data/
│   └── Program.cs
├── Quizmas.Server/
│   ├── Hubs/
│   │   └── GameHub.cs
│   ├── Services/
│   │   ├── LobbyService.cs
│   │   ├── GameService.cs
│   │   └── QuestionService.cs
│   ├── Models/
│   ├── Data/
│   │   └── questions.json
│   └── Program.cs
├── Quizmas.Shared/
│   ├── DTOs/
│   └── Enums/
└── Quizmas.sln
```

This is a suggested starting point, not a requirement to create every file immediately. Adjust the structure if a simpler implementation makes more sense.

## 5. Main application flow

### Home

Display two options:
- Host a game.
- Join a game.

### Create lobby

The host:
1. Enters a player name.
2. Creates a lobby.
3. Receives a four-digit lobby code.
4. Receives a shareable invitation URL.
5. Waits for other players.

The host is also a player.

### Join lobby

A player:
1. Enters a player name.
2. Enters a four-digit lobby code, or opens an invitation URL.
3. Joins the lobby.
4. Appears in the player list.

### Lobby

Display:
- Lobby code.
- Shareable URL.
- List of connected players.
- Start button for the host.

The game requires at least two players.

### Game

Display:
- Current question.
- Four answer options.
- Countdown timer.
- Player scores.
- Current round status.

The first correct answer wins the point. The question closes immediately after a correct answer.

The host manually advances to the next question.

### Results

Display:
- Final player rankings.
- Total points.
- Number of correct answers.
- Number of incorrect answers.
- Number of unanswered questions.
- Correct answer percentage.

Also highlight the player with the most correct answers.

## 6. Server-side services

### LobbyService

Responsible for:
- Creating lobbies.
- Generating unique four-digit codes.
- Adding players.
- Tracking disconnected players and restoring regular players who reconnect.
- Finding active lobbies.
- Managing host identity.

### GameService

Responsible for:
- Starting games.
- Selecting questions.
- Managing the current question.
- Processing answers.
- Awarding points.
- Managing timers.
- Advancing questions.
- Ending games.
- Calculating final statistics.

### QuestionService

Responsible for:
- Loading questions from JSON.
- Providing questions to games.
- Selecting the next question.
- Handling the end of the question list.
- Reporting missing or invalid question data clearly.

### GameHub

Responsible for:
- SignalR connections.
- Joining and leaving lobby groups.
- Receiving player and host actions.
- Sending game updates to clients.

Keep the hub relatively thin. Put game and lobby logic in the appropriate services.

## 7. SignalR events

Suggested server-to-client events:

- `LobbyUpdated`
- `GameStarted`
- `QuestionStarted`
- `PlayerAnswered`
- `QuestionEnded`
- `ScoreUpdated`
- `GameEnded`
- `PlayerDisconnected`

Suggested client-to-server hub methods:

- `CreateLobby`
- `JoinLobby`
- `StartGame`
- `SubmitAnswer`
- `NextQuestion`
- `EndGame`

Adjust names and payloads where necessary, but keep the communication contract consistent.

## 8. Implementation phases

Implement the project in the following phases.

### Phase 1 – Solution setup

- Create the solution.
- Create the three projects.
- Configure project references.
- Configure the client and server.
- Verify that both projects build and run.

### Phase 2 – UI foundation

Create the basic Christmas-themed UI.

Implement:
- Home page.
- Create lobby page.
- Join lobby page.
- Lobby page mockup.
- Game page mockup.
- Results page mockup.

At this stage, use mock data where necessary. Focus on layout, responsiveness, and visual consistency.

### Phase 3 – Lobby functionality

Implement:
- Lobby creation.
- Four-digit lobby codes.
- Player joining.
- Player names.
- Host identity.
- Player list updates through SignalR.
- Shareable invitation URL.

Verify that multiple browser sessions can join the same lobby.

### Phase 4 – Game initialization

Implement:
- Starting the game.
- Loading questions from JSON.
- Selecting a question.
- Sending the question to all players.
- Displaying the four answer options.

### Phase 5 – Answer processing and scoring

Implement:
- Answer submission.
- Server-side answer validation.
- First-correct-answer-wins behavior.
- One point per correct answer.
- Wrong-answer elimination for the current question.
- Preventing duplicate submissions.
- Updating player scores.

### Phase 6 – Timer and winner delay

Implement:
- Thirty-second question timer.
- Server-authoritative timer expiration.
- No automatic progression when the timer expires.
- Send the next question to everyone immediately, but blur it for the previous winner for five seconds and reject their answers during that delay.

### Phase 7 – Game progression and results

Implement:
- Host-controlled next question.
- Host-controlled game ending.
- Final rankings.
- Player statistics.
- Handling the end of the question list.
- Restoring disconnected regular players on the same device using a session token while the game remains active.
- Excluding an unfinished question from statistics when the host ends the game.

### Phase 8 – Testing and deployment

Test:
- Lobby creation and joining.
- Multiple simultaneous players.
- Host permissions.
- Answer processing.
- Timer behavior.
- Winner delay.
- Score calculation.
- Game ending.
- Disconnections.

Prepare the frontend for static hosting and the backend for separate hosting.

## 9. Important edge cases

- A lobby code must be unique among active lobbies.
- Lobby codes may contain leading zeroes.
- A player cannot join a lobby that does not exist.
- A new player cannot join a game that has already started; an existing regular player may reconnect.
- Only the host can start, advance, or end a game.
- A lobby needs at least two players to start.
- A player can only submit one answer per question.
- A correct answer immediately closes the question.
- Multiple simultaneous correct answers must never award multiple points.
- An expired timer does not automatically advance the game.
- If nobody answers correctly, nobody receives a point.
- If the previous question had no winner, there is no winner delay.
- If the question list is exhausted, end the game and show the results.
- If the host disconnects, end the lobby/game for the MVP.
- Other disconnected players are marked disconnected, retain their score in memory and may reconnect on the same device while the game remains active.

## 10. MVP scope

Keep the first version deliberately small.

Do not implement:
- Accounts.
- Database.
- Persistent game history.
- Custom questions.
- Chat.
- Spectators.
- Multiple game modes.
- Question categories.
- Difficulty settings.
- Offline support.
- PWA functionality.
- Admin tools.

The main success criterion is that multiple people can join a lobby from different devices, play a complete quiz together, and see the final results.