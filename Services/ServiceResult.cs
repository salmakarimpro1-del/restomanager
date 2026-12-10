namespace RestoManager.Services;

public record ServiceResult(bool Success, string? Error = null, int? Id = null)
{
    public static ServiceResult Ok(int? id = null) => new(true, null, id);
    public static ServiceResult Fail(string error) => new(false, error);
}
