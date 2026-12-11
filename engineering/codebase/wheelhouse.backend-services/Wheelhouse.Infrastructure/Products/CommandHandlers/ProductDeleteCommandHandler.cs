using Wheelhouse.Application;
using Wheelhouse.Application.Products;
using Wheelhouse.Application.Abstractions;
using Wheelhouse.Application.Products.Commands;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace Wheelhouse.Infrastructure.Products.CommandHandlers;

/// <summary>Handles <see cref="ProductDeleteCommand"/>; a product a target still runs stays.</summary>
public sealed class ProductDeleteCommandHandler(IProductsRepository products, ITargetsRepository targets)
    : ICommandHandler<ProductDeleteCommand, AppResult<Unit>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<Unit>> HandleAsync(ProductDeleteCommand request, CancellationToken cancellationToken)
    {
        var product = await products.GetBySlugAsync(request.Slug, cancellationToken);
        if (product is null)
            return AppResult<Unit>.Fail(AppErrorFactory.NotFound($"Product '{request.Slug}' was not found."));
        if (await targets.AnyForProductAsync(product.Id, cancellationToken))
            return AppResult<Unit>.Fail(AppErrorFactory.Conflict("Remove the product's environments first."));

        if (await products.DeleteAsync(product, cancellationToken) is Result.Failure failed)
            return AppResult<Unit>.Fail(failed.Error);
        return AppResult<Unit>.Ok(default);
    }
}
