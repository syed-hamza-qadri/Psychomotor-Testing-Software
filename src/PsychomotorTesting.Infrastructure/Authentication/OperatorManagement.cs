using Microsoft.EntityFrameworkCore;
namespace PsychomotorTesting.Infrastructure.Authentication;
public sealed partial class StagingAuthentication
{
    public void UpdateOperator(AuthSession session,long id,string username,string? newPassword)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            using var tx=db.Database.BeginTransaction();
            var admin=RequireSession(db,session,true);
            var account=db.Accounts.SingleOrDefault(a=>a.Id==id && a.Role=="Operator" && a.Enabled)
                ?? throw new ArgumentException("Active operator not found.");
            username=username.Trim();
            if(!ValidUsername(username))throw new ArgumentException("Username must contain 3–64 letters, digits, dots, underscores or hyphens.");
            var normalized=Normalize(username);
            if(db.Accounts.Any(a=>a.Id!=id && a.NormalizedUsername==normalized))
                throw new ArgumentException("Username already exists.");
            account.Username=username;account.NormalizedUsername=normalized;
            if(newPassword is not null)
            {
                account.PasswordRecord=PasswordRecords.Create(newPassword);
                account.FailedAttempts=0;account.FailureWindowUtc=null;account.LockedUntilUtc=null;
                Audit(db,admin.Id,"OperatorPasswordReset:"+id);
            }
            Audit(db,admin.Id,"OperatorUpdated:"+id);
            db.SaveChanges();tx.Commit();
        }
    }
    public void RemoveOperator(AuthSession session,long id)
    {
        lock(_gate)
        {
            using var connection=AuthDatabase.Open(_file,KeyText(),false);
            using var db=AuthDatabase.FromConnection(connection);
            using var tx=db.Database.BeginTransaction();
            var admin=RequireSession(db,session,true);
            var account=db.Accounts.SingleOrDefault(a=>a.Id==id && a.Role=="Operator" && a.Enabled)
                ?? throw new ArgumentException("Active operator not found.");
            account.Enabled=false;
            Audit(db,admin.Id,"OperatorRemoved:"+id);
            db.SaveChanges();tx.Commit();
        }
    }
}
