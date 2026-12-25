# Quizmas

Quizmas is a Christmas-themed real-time multiplayer quiz.

Create a lobby and share its four-digit code or invitation link. With at least two players, the host can start the quiz and advance after each question closes. Each player gets one guess in 30 seconds. The first correct answer earns a point and closes the question. The winner waits five seconds at the start of the next question.

The host can end the game at any time. The last question closing or the host disconnecting also ends the game. The leaderboard counts only completed questions, shares ranks for ties and calculates accuracy from answered questions. Results are not persisted.

Regular players can refresh `/game` or use **Rejoin game** in the same browser while the game is active. This requires browser storage. A disconnected player retains their score, guesses and winner delay. Hosts cannot reconnect.

The server loads `Quizmas.Server\Data\questions.json` in file order at startup. Each question needs a unique positive `id`, `question` text, four distinct `answers` and a zero-based `correctAnswerIndex`. Restart the server after changing the file.

## Run locally

Install the .NET 10 SDK, then run these commands from the solution directory in separate terminals:

```powershell
dotnet run --project Quizmas.Server --launch-profile http
dotnet run --project Quizmas.Client --launch-profile http
```

Open the client at `http://localhost:5050`. The server runs at `http://localhost:5126`. Use separate browser profiles to simulate different devices, each with its own saved session.

Run `dotnet build Quizmas.sln` and `dotnet test Quizmas.sln`. The tests include SignalR clients connected to the ASP.NET Core test server. No running services are required.

## Configuration

- **Client:** `Quizmas.Client\wwwroot\appsettings.json` → `BackendUrl` is the address of the server.
- **Server:** `AllowedOrigins` (array) lists the client origins allowed by CORS. Development values are in `appsettings.Development.json`; in production set e.g. `AllowedOrigins__0=https://your-client.onrender.com`. The server listens on the `PORT` environment variable when it is set (as on Render).

## Deploy from GitHub to Render

1. Push this directory as the repository root, including `render.yaml`. In Render select **New → Blueprint**, connect the GitHub repository and select the branch to deploy. Both services use this repository; keep the root directory at the repository root.
2. Enter the two public HTTPS origins below when prompted, without trailing slashes. Use the expected service URLs initially. Render may add a suffix to a service name.
3. After creation, compare both settings with the **actual** public URLs in Render. If different, update the values in each service's Environment settings and redeploy. The static site needs a fresh build when its backend URL changes.
4. Check that the server root returns `Quizmas server is running.` Open the static site in two browser profiles, create a lobby, join by invitation, and start a game. Refresh the guest's `/game` page to verify the rewrite and session recovery.

| Service | Environment variable | Example value |
| --- | --- | --- |
| `quizmas-server` (Docker Web Service) | `AllowedOrigins__0` | `https://quizmas-client.onrender.com` |
| `quizmas-client` (Static Site) | `BACKEND_URL` | `https://quizmas-server.onrender.com` |

The static build installs the .NET 10 SDK if needed, generates public Blazor production configuration and publishes only `artifacts/client/wwwroot`. Never put secrets in client configuration. The `/*` rewrite to `/index.html` supports page refreshes. The server does not serve the client. To deploy it independently, use `Quizmas.Server/Dockerfile` with the repository root as the Docker context and set the client origin as above. The server uses Render's `PORT` and `/` health check.

Pushes to the linked branch rebuild the affected service; shared project changes rebuild both. Keep **one backend instance**: lobbies and recovery tokens are in memory and are lost on restart, redeploy or free-tier spin-down. The first connection after idle time can take longer.
