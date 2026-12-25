using System.Globalization;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore;

namespace PsychomotorTesting.Infrastructure.Authentication;

internal sealed class CandidateEntity
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Department { get; set; } = "";
    public string BirthDate { get; set; } = "";
    public string Cnic { get; set; } = "";
    public string Mobile { get; set; } = "";
    public string Gender { get; set; } = "";
    public string NormGroup { get; set; } = "";
    public string Notes { get; set; } = "";
    public bool Consent { get; set; }
    public long RegisteredUtc { get; set; }
    public long ModifiedUtc { get; set; }
    public long CreatedById { get; set; }
    public long ModifiedById { get; set; }
    public long Revision { get; set; }
}
internal sealed class ConsentEvent
{
    public long Id { get; set; }
    public string CandidateId { get; set; } = "";
    public bool Recorded { get; set; }
    public long ActorId { get; set; }
    public long OccurredUtc { get; set; }
}
internal sealed class OrganizationEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Branch { get; set; } = "";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Website { get; set; } = "";
}
// Keep the old Department column and DTO fields for database/API compatibility.
// It is no longer collected by the workspace or changed when editing a candidate.
public static class CandidateNormGroups
{
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[]{"General","Drivers","Crane Operators","Heavy Equipment Operators"});
}

public sealed record CandidateInput(string Id,string Name,string Department,string BirthDate,string Gender,
    string NormGroup,bool Consent,string Notes,string Cnic="",string Mobile="");
public sealed record CandidateRecord(string Id,string Name,string Department,string BirthDate,string Gender,
    string NormGroup,bool Consent,string Notes,string Registered,long Revision,string Cnic="",string Mobile="");
public sealed record OrganizationRecord(string Name,string Branch,string Address,string Phone="",string Email="",string Website="")
{
    public static OrganizationRecord Default => new("Allied Rental Services Limited","",
        "Plot # E1, F1, Eastern Industrial Zone, Port Qasim Authority, Karachi, Pakistan",
        "+92-21-35066901","rental@aesl.com.pk","https://arsl.com.pk/");
}

public sealed partial class StagingAuthentication
{
    private static CandidateRecord ToRecord(CandidateEntity e) => new(e.Id,e.Name,e.Department,e.BirthDate,
        e.Gender,e.NormGroup,e.Consent,e.Notes,
        DateTimeOffset.FromUnixTimeSeconds(e.RegisteredUtc).ToLocalTime().ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),e.Revision,e.Cnic,e.Mobile);
    private static string Required(string value,int max,string name)
    {
        var result=value.Trim();
        if(result.Length==0 || result.Length>max || result.Any(char.IsControl))
            throw new ArgumentException($"{name} must contain 1–{max} characters.");
        return result;
    }
    private static string Optional(string value,int max,string name)
    {
        if(value.Length>max || value.Any(c=>char.IsControl(c) && c!='\n' && c!='\r' && c!='\t'))
            throw new ArgumentException($"{name} is too long or contains unsupported characters.");
        return value.Trim();
    }
    public IReadOnlyList<CandidateRecord> ListCandidates(AuthSession session)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            _=RequireSession(db,session,false);
            return db.Candidates.AsNoTracking().OrderBy(c=>c.Name).ThenBy(c=>c.Id).ToArray().Select(ToRecord).ToArray();
        }
    }
    public CandidateRecord SaveCandidate(AuthSession session,CandidateInput input,long? expectedRevision=null)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            using var tx=db.Database.BeginTransaction();
            // Registration is permitted for both roles; changes to an existing record
            // are admin-only until client policy approves operator editing.
            var actor=RequireSession(db,session,expectedRevision.HasValue);
            string id;
            if(expectedRevision.HasValue) id=Required(input.Id,64,"Candidate ID");
            else
            {
                if(!input.Consent)throw new ArgumentException("Record candidate consent before saving.");
                // The sequence allocation and candidate insert share one transaction.
                using var allocate=connection.CreateCommand();
                allocate.Transaction=(Microsoft.Data.Sqlite.SqliteTransaction)tx.GetDbTransaction();
                allocate.CommandText="UPDATE CandidateIdSequence SET LastIssued=LastIssued+1 WHERE Id=1 RETURNING LastIssued;";
                do
                {
                    var value=allocate.ExecuteScalar()??throw new InvalidOperationException("Candidate ID sequence unavailable.");
                    id="ARSL-"+Convert.ToInt64(value,CultureInfo.InvariantCulture).ToString("D6",CultureInfo.InvariantCulture);
                }while(db.Candidates.Any(c=>c.Id==id));
            }
            var name=Required(input.Name,120,"Full name");
            // Department is a retired field. New registrations without a legacy value use a sentinel.
            var department=expectedRevision is null?Optional(input.Department,100,"Legacy department"):"";
            if(department.Length==0)department="Not specified";
            var birth=input.BirthDate.Trim();
            var today=DateOnly.FromDateTime(_clock.GetLocalNow().DateTime);
            if(!DateOnly.TryParseExact(birth,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)
                || date>today.AddYears(-18))
                throw new ArgumentException("Enter a valid date of birth. Candidate must be at least 18 years old.");
            var cnic=CandidateIdentity.NormalizeCnic(input.Cnic);
            var mobile=CandidateIdentity.NormalizeMobile(input.Mobile);
            if(db.Candidates.Any(c=>c.Cnic==cnic && c.Id!=id))
                throw new ArgumentException("This CNIC is already registered.");
            if(input.Gender is not ("Not specified" or "Male" or "Female" or "Other / prefer not to say"))
                throw new ArgumentException("Invalid gender selection.");
            if(!CandidateNormGroups.All.Contains(input.NormGroup))
                throw new ArgumentException("Invalid norm group.");
            var notes=Optional(input.Notes,2000,"Notes");
            var entity=db.Candidates.SingleOrDefault(c=>c.Id==id);
            bool changed;
            if(expectedRevision is null)
            {
                if(entity is not null)throw new ArgumentException("Candidate ID already exists.");
                entity=new CandidateEntity{Id=id,Department=department,RegisteredUtc=Now,CreatedById=actor.Id,Revision=0};
                db.Candidates.Add(entity);
                changed=true;
            }
            else
            {
                if(entity is null || entity.Revision!=expectedRevision.Value)
                    throw new InvalidOperationException("Candidate changed. Reopen the profile.");
                changed=entity.Consent!=input.Consent;
            }
            entity.Cnic=cnic;entity.Mobile=mobile;entity.Name=name; entity.BirthDate=birth;
            entity.Gender=input.Gender; entity.NormGroup=input.NormGroup; entity.Notes=notes;
            entity.Consent=input.Consent; entity.ModifiedUtc=Now; entity.ModifiedById=actor.Id; entity.Revision++;
            if(changed)db.ConsentEvents.Add(new ConsentEvent{CandidateId=id,Recorded=input.Consent,ActorId=actor.Id,OccurredUtc=Now});
            Audit(db,actor.Id,expectedRevision.HasValue?"CandidateUpdated":"CandidateRegistered");
            db.SaveChanges(); tx.Commit();
            return ToRecord(entity);
        }
    }
    public OrganizationRecord GetOrganization(AuthSession session)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            _=RequireSession(db,session,false);
            var entry=db.Organizations.AsNoTracking().SingleOrDefault(x=>x.Id==1);
            return entry is null?OrganizationRecord.Default:new(entry.Name,entry.Branch,entry.Address,entry.Phone,entry.Email,entry.Website);
        }
    }
    public void SaveOrganization(AuthSession session,OrganizationRecord profile)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            using var tx=db.Database.BeginTransaction();
            var actor=RequireSession(db,session,true);
            var name=Required(profile.Name,160,"Company name");
            var branch=Optional(profile.Branch,120,"Testing centre");
            var address=Optional(profile.Address,500,"Address");
            var current=db.Organizations.SingleOrDefault(x=>x.Id==1);
            if(current is null){ current=new OrganizationEntity{Id=1}; db.Organizations.Add(current);}
            current.Name=name;current.Branch=branch;current.Address=address;
            current.Phone=Optional(profile.Phone,80,"Phone");current.Email=Optional(profile.Email,200,"Email");current.Website=Optional(profile.Website,200,"Website");
            Audit(db,actor.Id,"OrganizationUpdated");db.SaveChanges();tx.Commit();
        }
    }
}
