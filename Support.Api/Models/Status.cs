namespace Support.Api.Models;

// Етапи опрацювання заявки. Їхні числові значення зберігаються у БД і передаються в API.
public enum Status
{
    New,
    InProgress,
    Resolved,
    Closed
}
