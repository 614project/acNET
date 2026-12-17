using AcNET.Shop;
using static AcNET.SolvedQuery;

namespace AcNET;

public partial class SolvedAPI
{
    #region Shop
    /// <summary>
    /// 별가루 상점의 상품 목록을 가져옵니다. (<c>GET /shop</c>)
    /// </summary>
    /// <remarks>사용자 토큰 필요 (scope: <c>TODO: 명세 확인</c>)</remarks>
    /// <param name="cancellationToken">취소 토큰</param>
    public Task<SolvedResult<SolvedShop>> GetShopAsync(CancellationToken cancellationToken = default)
        => GetAsync<SolvedShop>("shop", Lang(), cancellationToken);

    /// <summary>
    /// 상점의 상품을 별가루로 삽니다. (<c>POST /account/shop/listings/{id}/buy</c>)
    /// </summary>
    /// <remarks>
    /// 사용자 토큰 필요 (scope: <c>TODO: 명세 확인</c>). 별가루가 실제로 쓰입니다.
    /// 응답을 받지 못해 결과를 알 수 없을 때는 같은 <paramref name="requestId"/> 로 다시 시도하세요.
    /// </remarks>
    /// <param name="listingId">상품 ID (<see cref="SolvedShopListing.Id"/>)</param>
    /// <param name="price">상품 가격 (<see cref="SolvedShopListing.Price"/>)</param>
    /// <param name="units">사는 개수 (<see cref="SolvedShopListing.Units"/>)</param>
    /// <param name="requestId">요청 ID. null 이면 새로 만듭니다.</param>
    /// <param name="cancellationToken">취소 토큰</param>
    /// <returns>산 뒤에 남은 별가루</returns>
    public Task<SolvedResult<SolvedShopPurchase>> BuyShopListingAsync(int listingId, int price, int units, Guid? requestId = null, CancellationToken cancellationToken = default)
        => SendJsonAsync<SolvedShopPurchase>(
            HttpMethod.Post,
            $"account/shop/listings/{Segment(listingId)}/buy",
            new BuyBody { Price = price, Units = units, RequestId = requestId ?? Guid.NewGuid() },
            cancellationToken);

    internal sealed class BuyBody
    {
        public int Price { get; set; }
        public int Units { get; set; }
        public Guid RequestId { get; set; }
    }
    #endregion
}
