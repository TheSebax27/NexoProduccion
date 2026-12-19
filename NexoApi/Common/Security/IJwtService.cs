namespace NexoApi.Common.Security
{
    public interface IJwtService
    {

        String GenerateAccessToken(int usuarioId, string username, string rol, int? centroCostoId, bool soloVerAsignados = false, int tokenVersion = 0);
        String GenerateRefreshToken();

    }
}
