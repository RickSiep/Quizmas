using System.Text.Json.Serialization;

namespace Quizmas.Shared.DTOs;

public record ClockDto(int QuestionNumber, int SecondsLeft, int DelaySecondsLeft);

public record GameDto(
    int Revision,
    ClockDto Clock,
    string Question,
    IReadOnlyList<string> Answers,
    IReadOnlyList<PlayerDto> Players,
    IReadOnlyList<Guid> Answered,
    Guid? DelayedPlayerId,
    Guid? WinnerId,
    bool HasNextQuestion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? CorrectAnswerIndex)
{
    [JsonIgnore]
    public bool IsClosed => CorrectAnswerIndex.HasValue;
}
