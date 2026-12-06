namespace CakeShop.Domain.Common;

public interface IBranchScoped
{
    Guid BranchId { get; set; }
}
