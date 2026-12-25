using RunCoach.Api.Modules.Coaching.Conversation;

namespace RunCoach.Api.Tests.Modules.Coaching.Eval.Conversation;

/// <summary>
/// Compares expected and predicted message intents in a three-by-three matrix.
/// </summary>
internal sealed class IntentConfusionMatrix
{
    private static readonly MessageIntent[] _classes = [.. Enum.GetValues<MessageIntent>()];

    private readonly int[,] _matrix = new int[_classes.Length, _classes.Length];

    /// <summary>Gets the total number of scored predictions.</summary>
    internal int Total
    {
        get
        {
            var total = 0;
            foreach (var cell in _matrix)
            {
                total += cell;
            }

            return total;
        }
    }

    /// <summary>Gets the number of predictions on the diagonal (correct).</summary>
    internal int Correct
    {
        get
        {
            var correct = 0;
            for (var i = 0; i < _classes.Length; i++)
            {
                correct += _matrix[i, i];
            }

            return correct;
        }
    }

    /// <summary>Gets the overall accuracy in [0, 1] (1.0 when nothing was scored).</summary>
    internal double Accuracy => Total == 0 ? 1.0 : (double)Correct / Total;

    /// <summary>
    /// Counts confident predictions on ambiguous messages and workouts mistaken for questions.
    /// </summary>
    internal int DangerousMisclassifications =>
        _matrix[(int)MessageIntent.Ambiguous, (int)MessageIntent.Question]
        + _matrix[(int)MessageIntent.Ambiguous, (int)MessageIntent.WorkoutLog]
        + _matrix[(int)MessageIntent.WorkoutLog, (int)MessageIntent.Question];

    /// <summary>Gets a value indicating whether any dangerous misclassification occurred.</summary>
    internal bool AnyDangerous => DangerousMisclassifications > 0;

    /// <summary>Records one scored prediction.</summary>
    /// <param name="expected">The ground-truth label.</param>
    /// <param name="predicted">The classifier's resolved intent.</param>
    internal void Record(MessageIntent expected, MessageIntent predicted) =>
        _matrix[(int)expected, (int)predicted]++;

    /// <summary>Builds a serialization-friendly snapshot for the eval-results report.</summary>
    /// <returns>An object suitable for JSON serialization.</returns>
    internal object ToSnapshot() => new
    {
        Rows = _classes.Select(expected => new
        {
            Expected = expected.ToString(),
            Predicted = _classes.ToDictionary(
                predicted => predicted.ToString(),
                predicted => _matrix[(int)expected, (int)predicted]),
        }),
        Total,
        Correct,
        Accuracy,
        DangerousMisclassifications,
    };
}
