using Microsoft.AspNetCore.Http;

namespace HasreVet.Tests;

// Each simulated request has its own principal; the framework accessor shares AsyncLocal state.
internal sealed class TestHttpBaglamErisimcisi : IHttpContextAccessor
{
    public HttpContext? HttpContext { get; set; }
}
