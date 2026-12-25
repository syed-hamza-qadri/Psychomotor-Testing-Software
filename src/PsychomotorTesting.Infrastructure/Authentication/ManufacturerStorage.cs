using Microsoft.EntityFrameworkCore;
namespace PsychomotorTesting.Infrastructure.Authentication;
internal sealed class ManufacturerEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Address { get; set; } = "";
    public string Website { get; set; } = "";
}
public sealed record ManufacturerRecord(string Name,string Contact,string Address,string Website="",string Phone="")
{
    public static ManufacturerRecord Default => new("Endura Logics","info@enduralogics.com","Karachi, Pakistan","https://enduralogics.com/","+923023021237");
}
public sealed partial class StagingAuthentication
{
    public ManufacturerRecord GetManufacturer(AuthSession session)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            _=RequireSession(db,session,false);
            // Manufacturer identity is supplied with this build, not editable database content.
            // Legacy rows are retained for compatibility and ignored.
            return ManufacturerRecord.Default;
        }
    }
    public void SaveManufacturer(AuthSession session,ManufacturerRecord profile)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            _=RequireSession(db,session,false);
            throw new UnauthorizedAccessException("Manufacturer information is fixed by the application and cannot be edited.");
        }
    }
}
