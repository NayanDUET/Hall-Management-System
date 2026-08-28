namespace SHMS.Web.Models.Enums;

/// <summary>
/// Physical room categories. The numeric value intentionally matches the bed count
/// for the fixed-size types so seeding and validation can cross-check capacity.
/// </summary>
public enum RoomType
{
    Single = 1,
    Double = 2,
    Triple = 3,
    Quad = 4,
    Dormitory = 8
}
