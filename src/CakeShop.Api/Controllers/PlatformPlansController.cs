using CakeShop.Api.Authorization;
using CakeShop.Application.Plans;
using CakeShop.Infrastructure.Plans;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers;

[ApiController]
[Route("api/v1/platform/plans")]
public sealed class PlatformPlansController(PlatformPlansService plans) : ControllerBase
{
    [HttpGet]
    [HasPermission("platform.plans.view")]
    public async Task<ActionResult<IReadOnlyList<PlanResponse>>> ListPlans(CancellationToken ct) => Ok(await plans.ListPlansAsync(ct));

    [HttpPost]
    [HasPermission("platform.plans.manage")]
    public async Task<ActionResult<PlanResponse>> CreatePlan(PlanRequest request, CancellationToken ct)
    {
        var result = await plans.SavePlanAsync(null, request, ct);
        return CreatedAtAction(nameof(ListPlans), result);
    }

    [HttpPut("{planId:guid}")]
    [HasPermission("platform.plans.manage")]
    public async Task<ActionResult<PlanResponse>> UpdatePlan(Guid planId, PlanRequest request, CancellationToken ct) =>
        await Execute(() => plans.SavePlanAsync(planId, request, ct));

    [HttpGet("flags")]
    [HasPermission("platform.flags.view")]
    public async Task<ActionResult<IReadOnlyList<FeatureFlagResponse>>> ListFlags(CancellationToken ct) => Ok(await plans.ListFlagsAsync(ct));

    [HttpPost("flags")]
    [HasPermission("platform.flags.manage")]
    public async Task<ActionResult<FeatureFlagResponse>> CreateFlag(FeatureFlagRequest request, CancellationToken ct) => Ok(await plans.SaveFlagAsync(null, request, ct));

    [HttpPut("flags/{flagId:guid}")]
    [HasPermission("platform.flags.manage")]
    public async Task<ActionResult<FeatureFlagResponse>> UpdateFlag(Guid flagId, FeatureFlagRequest request, CancellationToken ct) =>
        await Execute(() => plans.SaveFlagAsync(flagId, request, ct));

    [HttpPut("{planId:guid}/flags/{flagId:guid}")]
    [HasPermission("platform.flags.manage")]
    public async Task<ActionResult<PlanFeatureFlagResponse>> SetPlanFlag(Guid planId, Guid flagId, PlanFeatureFlagRequest request, CancellationToken ct) =>
        await Execute(() => plans.SetPlanFlagAsync(planId, flagId, request, ct));

    [HttpGet("{planId:guid}/flags")]
    [HasPermission("platform.flags.view")]
    public async Task<ActionResult<IReadOnlyList<PlanFeatureFlagValueResponse>>> GetPlanFlags(Guid planId, CancellationToken ct) =>
        await Execute(() => plans.GetPlanFlagsAsync(planId, ct));

    [HttpGet("tenants/{tenantId:guid}")]
    [HasPermission("platform.plans.view")]
    public async Task<ActionResult<TenantPlanResponse>> GetTenantPlan(Guid tenantId, CancellationToken ct) => Ok(await plans.GetTenantPlanAsync(tenantId, ct));

    [HttpPut("tenants/{tenantId:guid}")]
    [HasPermission("platform.plans.manage")]
    public async Task<ActionResult<TenantPlanResponse>> AssignTenantPlan(Guid tenantId, AssignTenantPlanRequest request, CancellationToken ct) =>
        await Execute(() => plans.AssignTenantPlanAsync(tenantId, request, ct));

    [HttpGet("tenants/{tenantId:guid}/overrides")]
    [HasPermission("platform.flags.view")]
    public async Task<ActionResult<IReadOnlyList<TenantFeatureFlagOverrideResponse>>> GetOverrides(Guid tenantId, CancellationToken ct) =>
        Ok(await plans.GetTenantOverridesAsync(tenantId, ct));

    [HttpPut("tenants/{tenantId:guid}/overrides/{flagId:guid}")]
    [HasPermission("platform.flags.manage")]
    public async Task<ActionResult<TenantFeatureFlagOverrideResponse>> SetOverride(Guid tenantId, Guid flagId,
        TenantFeatureFlagOverrideRequest request, CancellationToken ct) => await Execute(() => plans.SetTenantOverrideAsync(tenantId, flagId, request, ct));

    private static async Task<ActionResult<T>> Execute<T>(Func<Task<T>> action)
    {
        try { return new OkObjectResult(await action()); }
        catch (KeyNotFoundException exception) { return new NotFoundObjectResult(new { code = "NOT_FOUND", message = exception.Message }); }
    }
}
