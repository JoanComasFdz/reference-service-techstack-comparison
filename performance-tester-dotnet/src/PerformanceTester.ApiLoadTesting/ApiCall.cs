using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Payloads;

namespace PerformanceTester.ApiLoadTesting;

/// <summary>
/// The call an API test makes over and over: the request, and what its answer must be to count as a success.
/// </summary>
/// <param name="Method">The HTTP method, such as <c>GET</c>.</param>
/// <param name="Url">The endpoint.</param>
/// <param name="Body">
/// The body, sent as <c>application/json</c> and rendered for each call (<c>{{seq}}</c> is the call's number in the
/// test, from 0); none for a call without a body.
/// </param>
/// <param name="Status">The status the answer must have.</param>
/// <param name="IntegerField">A field of the JSON answer that must hold a whole number too; none to check only the status.</param>
public sealed record ApiCall(
    HttpMethod Method,
    TargetUrl Url,
    Option<PayloadTemplate> Body,
    ExpectedStatus Status,
    Option<ResponseField> IntegerField);
