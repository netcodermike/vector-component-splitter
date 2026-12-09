using System.Text.Json;

try
{
    if (args.Length != 1) throw new ArgumentException("Pass one JSON input file");
    using var data = JsonDocument.Parse(File.ReadAllText(args[0]));
    Console.WriteLine(JsonSerializer.Serialize(Analyze(data.RootElement)));
    return 0;
}
catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or FormatException
                               or ArgumentException or InvalidOperationException
                               or KeyNotFoundException or OverflowException)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}

static object Analyze(JsonElement input)
{
    var vector = input.GetProperty("vector").EnumerateArray().Select(value => value.GetDouble()).ToArray();
    var direction = input.GetProperty("direction").EnumerateArray().Select(value => value.GetDouble()).ToArray();
    if (vector.Length == 0 || vector.Length != direction.Length ||
        vector.Concat(direction).Any(value => !double.IsFinite(value)))
        throw new ArgumentException("Use matching finite vectors");
    double directionScale = direction.Max(Math.Abs);
    if (directionScale == 0) throw new ArgumentException("Direction must be nonzero");
    double vectorScale = vector.Max(Math.Abs);
    double scale = vectorScale == 0 ? 1 : vectorScale;
    var scaledVector = vector.Select(value => value / scale).ToArray();
    var scaledDirection = direction.Select(value => value / directionScale).ToArray();
    double directionSquared = scaledDirection.Sum(value => value * value);
    double dot = scaledVector.Zip(scaledDirection, (left, right) => left * right).Sum();
    double coefficient = dot / directionSquared;
    var scaledParallel = scaledDirection.Select(value => value * coefficient).ToArray();
    var scaledPerpendicular = scaledVector.Zip(scaledParallel, (value, projection) => value - projection).ToArray();
    var parallel = scaledParallel.Select(value => Math.Round(value * scale, 8)).ToArray();
    var perpendicular = scaledPerpendicular.Select(value => Math.Round(value * scale, 8)).ToArray();
    if (parallel.Concat(perpendicular).Any(value => !double.IsFinite(value)))
        throw new ArgumentException("Calculation exceeds numeric range");
    double normalizedDot = scaledParallel.Zip(scaledPerpendicular, (left, right) => left * right).Sum();
    double unroundedDot = normalizedDot * scale * scale;
    double? componentDot = double.IsFinite(unroundedDot) ? Math.Round(unroundedDot, 8) : null;
    if (input.TryGetProperty("includeMetrics", out var metrics) && metrics.GetBoolean())
    {
        double vectorSquared = scaledVector.Sum(value => value * value);
        double? angleDegrees = vectorScale == 0 ? null :
            Math.Acos(Math.Clamp(dot / Math.Sqrt(vectorSquared * directionSquared), -1, 1)) * 180 / Math.PI;
        double parallelSquared = scaledParallel.Sum(value => value * value);
        double perpendicularSquared = scaledPerpendicular.Sum(value => value * value);
        double normProduct = Math.Sqrt(parallelSquared) * Math.Sqrt(perpendicularSquared);
        double relativeOrthogonalityError = normProduct == 0 ? 0 : Math.Abs(normalizedDot) / normProduct;
        return new { parallel, perpendicular, componentDot, angleDegrees, relativeOrthogonalityError };
    }
    return new { parallel, perpendicular, componentDot };
}
