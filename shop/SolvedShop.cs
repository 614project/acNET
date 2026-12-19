using AcNET.Type;

namespace AcNET.Shop;

/// <summary>
/// 별가루 상점입니다. (<see cref="SolvedAPI.GetShopAsync"/>)
/// </summary>
public class SolvedShop : Jsonable
{
    /// <summary>요청한 사용자가 가진 별가루입니다.</summary>
    public int Stardusts { get; set; }
    /// <summary>상점에서 파는 상품 목록입니다.</summary>
    public List<SolvedShopListing> Listings { get; set; } = [];
}

/// <summary>
/// 상점에서 파는 상품 하나입니다. 같은 물건도 묶음(<see cref="Units"/>)마다 다른 상품(<see cref="Id"/>)입니다.
/// </summary>
public class SolvedShopListing : Jsonable
{
    /// <summary>상품 ID 입니다. 구매할 때 사용합니다. (<see cref="SolvedAPI.BuyShopListingAsync"/>)</summary>
    public int Id { get; set; }
    /// <summary>한 번에 사는 개수입니다.</summary>
    public int Units { get; set; }
    /// <summary>사용 기간(일)입니다. 기간이 없는 상품은 null 입니다.</summary>
    public int? DurationDays { get; set; }
    /// <summary>가격(별가루)입니다.</summary>
    public int Price { get; set; }
    /// <summary>판매가 끝나는 시각입니다. 기한이 없는 상품은 null 입니다.</summary>
    public string? AvailableUntil { get; set; }
    /// <summary>
    /// 판매가 끝나는 시각을 C# DateTimeOffset 으로 가져옵니다.
    /// </summary>
    public DateTimeOffset? GetAvailableUntil => SolvedConverter.ToTime(AvailableUntil);
    /// <summary>상품의 종류입니다.</summary>
    public SolvedShopListingKind Kind { get; set; }
    /// <summary>상품의 key 입니다. 묶음만 다른 상품은 key 가 같습니다.</summary>
    public string Key { get; set; } = string.Empty;
    /// <summary>상품 이름입니다.</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>상품 설명입니다. 설명이 없으면 빈 문자열입니다.</summary>
    public string Description { get; set; } = string.Empty;
    /// <summary>상품 이미지 주소입니다.</summary>
    public string ImageUrl { get; set; } = string.Empty;
    /// <summary>요청한 사용자가 가진 개수입니다. 개수로 세지 않는 상품은 null 입니다.</summary>
    public int? Held { get; set; }
    /// <summary>가질 수 있는 최대 개수입니다. 제한이 없으면 null 입니다.</summary>
    public int? MaxUnits { get; set; }
    /// <summary>살 수 없는 이유입니다. 살 수 있으면 null 입니다.</summary>
    public SolvedShopBlockReason? Blocked { get; set; }
    /// <summary>사용하면 무작위로 하나를 뽑는 상품인지 나타냅니다.</summary>
    public bool Draws { get; set; }
    /// <summary>뽑을 수 있는 것을 모두 모았는지 나타냅니다. 뽑기 상품이 아니면 null 입니다.</summary>
    public bool? DrawComplete { get; set; }
}

/// <summary>
/// 상품을 산 결과입니다. (<see cref="SolvedAPI.BuyShopListingAsync"/>)
/// </summary>
public class SolvedShopPurchase : Jsonable
{
    /// <summary>산 뒤에 남은 별가루입니다.</summary>
    public int Stardusts { get; set; }
}
