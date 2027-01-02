namespace PerformanceTester.Infrastructure.Payloads;

/// <summary>What a <see cref="PayloadTemplate"/>'s placeholders are filled with for one message.</summary>
/// <param name="Sequence">The message's number in its batch, from 0: <c>{{seq}}</c>, and the turn of <c>{{pick}}</c> and <c>{{cycle}}</c>.</param>
/// <param name="Id">An ID no other message of the run has: <c>{{id}}</c>.</param>
/// <param name="Now">When the message is built: <c>{{now}}</c>.</param>
public sealed record PayloadValues(int Sequence, string Id, DateTimeOffset Now);
