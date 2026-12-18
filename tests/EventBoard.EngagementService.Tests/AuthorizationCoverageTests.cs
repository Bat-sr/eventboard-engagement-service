using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Xunit;

namespace EventBoard.EngagementService.Tests;

/// <summary>Every controller action must say who may call it ([Authorize] or [AllowAnonymous]). Nothing is open by accident.</summary>
public class AuthorizationCoverageTests
{
    [Fact]
    public void Every_action_declares_its_authorization()
    {
        var controllers = typeof(Program).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract);

        var missing = new List<string>();
        foreach (var controller in controllers)
        {
            var classHas = controller.GetCustomAttributes(true).Any(a => a is IAuthorizeData || a is IAllowAnonymous);
            var actions = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes(true).Any(a => a is HttpMethodAttribute));

            foreach (var action in actions)
            {
                var has = classHas || action.GetCustomAttributes(true).Any(a => a is IAuthorizeData || a is IAllowAnonymous);
                if (!has) missing.Add(controller.Name + "." + action.Name);
            }
        }

        Assert.Empty(missing);
    }
}
