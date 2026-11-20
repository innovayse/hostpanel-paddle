using System.Net;

namespace Innovayse.Hostpanel.Plugins.Paddle.Tests.Support;

/// <summary>One canned answer of the fake Paddle.</summary>
/// <param name="Status">The HTTP status to answer.</param>
/// <param name="Body">The JSON body to answer.</param>
/// <param name="Throws">An exception to throw instead of answering, standing for a broken connection or a timeout; <see langword="null"/> to answer.</param>
/// <param name="Stalls"><see langword="true"/> to never answer, as a silent server does: the call ends only when its request is canceled, which the client does when its clock passes the timeout.</param>
internal sealed record FakeReply(HttpStatusCode Status, string Body, Exception? Throws = null, bool Stalls = false);
