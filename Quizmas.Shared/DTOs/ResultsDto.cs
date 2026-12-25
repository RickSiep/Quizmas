namespace Quizmas.Shared.DTOs;

public record ResultsDto(int CompletedQuestions, IReadOnlyList<PlayerResultDto> Players, bool HostDisconnected);

public record PlayerResultDto(
    Guid Id, string Name, int Rank, bool IsTied, int Points, int Correct,
    int Incorrect, int Unanswered, decimal CorrectPercentage, bool MostCorrect);
