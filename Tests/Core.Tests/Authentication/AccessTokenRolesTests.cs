using System.Text;
using Musify.Native.Core.Authentication;

namespace Musify.Native.Core.Tests.Authentication
{
    public sealed class AccessTokenRolesTests
    {
        [Fact]
        public void AZitadelAdministratorRoleIsRecognized()
        {
            var token = Jwt("""{"sub":"1","urn:zitadel:iam:org:project:roles":{"administrator":{"org":"example"}}}""");

            Assert.True(AccessTokenRoles.HasAdministratorRole(token));
        }

        [Theory]
        [InlineData("""{"sub":"1"}""")]
        [InlineData("""{"sub":"1","urn:zitadel:iam:org:project:roles":{"listener":{"org":"example"}}}""")]
        [InlineData("""{"sub":"1","urn:zitadel:iam:org:project:roles":["administrator"]}""")]
        public void TokensWithoutTheAdministratorRoleAreNotAdministrators(string payload) =>
            Assert.False(AccessTokenRoles.HasAdministratorRole(Jwt(payload)));

        [Theory]
        [InlineData("opaque-token")]
        [InlineData("header.%%%.signature")]
        [InlineData("header.bm90LWpzb24.signature")]
        public void UnreadableTokensAreNotAdministrators(string token) =>
            Assert.False(AccessTokenRoles.HasAdministratorRole(token));

        static string Jwt(string payload) =>
            $"header.{Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.signature";
    }
}
