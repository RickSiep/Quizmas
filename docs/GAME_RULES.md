# Quizmas – Game Rules

This document defines the gameplay rules for Quizmas.

The server must enforce these rules. The client only displays the current game state and sends player actions.

## 1. Lobby rules

- A player can host a new lobby.
- The host must enter a player name.
- The host is automatically added as a player.
- Every lobby receives a unique four-digit code.
- A lobby code can contain leading zeroes.
- Other players can join using the code or invitation URL.
- Players must enter a name when joining.
- A lobby requires at least two players before the host can start the game.
- Only the host can start the game.
- New players cannot join after the game has started. Existing regular players may reconnect.

## 2. Starting a game

When the host starts the game:

- The lobby enters the game state.
- The server selects the first question.
- All connected players receive the question.
- The question timer starts at 30 seconds.
- All players can submit one answer.

## 3. Question format

Each question contains:

- A question.
- Four possible answers.
- One correct answer.

Questions are loaded from a JSON file.

Missing, empty, malformed, or invalid question data must produce a clear error.

Example:

```json
{
  "id": 1,
  "question": "What is the capital of Australia?",
  "answers": [
    "Sydney",
    "Canberra",
    "Melbourne",
    "Perth"
  ],
  "correctAnswerIndex": 1
}
```

The correct answer must never be exposed to clients before the question has ended.

## 4. Answer rules

- Every player can submit only one answer per question.
- The server validates the submitted answer.
- If a player answers incorrectly, they are eliminated for the current question.
- An eliminated player cannot submit another answer for that question.
- If a player answers correctly first, they win the question.
- The first correct answer awards exactly one point.
- Once a correct answer has been submitted, the question immediately closes.
- No further answers are accepted after the question closes.
- Players who have not answered when the question closes receive no points.

The server determines which correct answer was submitted first. Client timestamps must not be trusted.

If multiple answers arrive at nearly the same time, the server processes them sequentially. Only the first accepted correct answer wins.

## 5. Timer rules

- Every question has a 30-second timer.
- The timer starts when the server starts the question.
- The timer is authoritative on the server.
- Clients display the remaining time.
- When the timer reaches zero, the question closes.
- If nobody answers correctly before the timer expires, nobody receives a point.
- The game does not automatically advance when the timer expires.
- The host must manually advance to the next question.

## 6. Previous winner delay

The next question is sent to everyone immediately. The previous winner's client blurs the question for five seconds.

For example:

1. Question 1 starts for everyone.
2. Player A answers correctly and wins.
3. The host advances to Question 2.
4. Question 2 becomes visible to all other players immediately.
5. Player A's question is blurred for five seconds.

Important:
- The next question's timer starts at the same time for everyone.
- The winner therefore has five seconds less to answer.
- The delay applies only to the player who won the immediately previous question.
- If a question has no winner, nobody receives a delay on the next question.
- The server must reject answers from a delayed player until their question becomes available.
- The blur is a visual handicap, not a security guarantee: the question has already been sent to the client.

The delay must not prevent the host from using host controls.

## 7. Scoring

- A correct answer awards one point.
- An incorrect answer awards zero points.
- An unanswered question awards zero points.
- No additional points are awarded for speed.
- A player can earn at most one point per question.

Scores are maintained by the server.

## 8. Host controls

The host can:

- Start the game.
- Advance to the next question.
- End the game.

Only the host can use these controls.

The host can advance after a question has ended because:
- Someone answered correctly.
- All connected players answered incorrectly.
- The timer expired.

The host does not need to wait for every player to answer.

The host can end the game at any time.

## 9. Game completion

The game ends when:

- The host manually ends it.
- There are no more questions available.

When the game ends, all players are shown the results screen.

If the host ends the game during a question, that unfinished question does not count towards statistics.

## 10. Results and statistics

Display the following statistics for every player:

- Total points.
- Correct answers.
- Incorrect answers.
- Unanswered questions.
- Correct answer percentage.

Correct answer percentage:

`Correct answers / Total answered questions * 100`

If a player has not answered any questions, display 0%.

Sort players by total points, highest first.

If players have the same number of points, display them as tied. Do not invent a tie-breaking rule.

Also highlight the player with the most correct answers.

## 11. Disconnections

For the MVP:

- If a regular player disconnects, mark them disconnected and retain their score in memory. They may reconnect on the same device using a session token while the game remains active.
- If the host disconnects, end the lobby/game.
- Player state is not persisted across server restarts.
- Update the remaining players through SignalR.

## 12. Important implementation principle

The server is authoritative.

The client must never decide:
- Whether an answer is correct.
- Who won a question.
- Whether a player receives a point.
- Whether the timer has expired.
- Whether a player is allowed to answer.

The client only sends actions and displays server-confirmed state.