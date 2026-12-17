using Musify.Native.Core.Api.Http;

namespace Musify.Native.Core.Tests.Api
{
    public sealed class QueryParameterTests
    {
        [Fact]
        public void BuildQueryJoinsEscapedParametersAndSkipsMissingValues()
        {
            var query = MusifyApiHttp.BuildQuery(
                new QueryParameter("name", "rock & roll"),
                new QueryParameter("genre", null),
                new QueryParameter("pageNumber", 2));

            Assert.Equal("name=rock%20%26%20roll&pageNumber=2", query);
        }

        [Fact]
        public void BuildQueryWithoutParametersIsEmpty() => Assert.Equal(string.Empty, MusifyApiHttp.BuildQuery());
    }
}
