using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using NexoWeb.Common.Auth;
using NexoWeb.Common.Dtos;

namespace NexoWeb.Common.ApiClient;

public class NexoApiClient : INexoApiClient
{
    private readonly HttpClient _http;
    private readonly AuthStateService _authState;
    private readonly NavigationManager _navegacion;

    // Case-insensitive para tolerar camelCase de la API y PascalCase de los DTOs
    private static readonly JsonSerializerOptions _jsonOpts = new() { PropertyNameCaseInsensitive = true };

    private record ErrorDto(string? Error);

    private readonly SemaphoreSlim _renovarLock = new(1, 1);

    public NexoApiClient(HttpClient http, AuthStateService authState, NavigationManager navegacion)
    {
        _http = http;
        _authState = authState;
        _navegacion = navegacion;
    }

    public async Task<LoginResponse?> LoginAsync(LoginRequest request)
    {
        var respuesta = await _http.PostAsJsonAsync("api/auth/login", request);

        if (!respuesta.IsSuccessStatusCode)
            return null;

        return await respuesta.Content.ReadFromJsonAsync<LoginResponse>(_jsonOpts);
    }

    public async Task<T?> GetAsync<T>(string ruta)
    {
        var resp = await EjecutarConRenovacionAsync(() => _http.GetAsync(ruta));
        await ValidarRespuestaAsync(resp);
        return await resp.Content.ReadFromJsonAsync<T>(_jsonOpts);
    }

    public async Task<T?> GetAsync<T>(string ruta, CancellationToken ct)
    {
        var resp = await EjecutarConRenovacionAsync(() => _http.GetAsync(ruta, ct));
        await ValidarRespuestaAsync(resp);
        return await resp.Content.ReadFromJsonAsync<T>(_jsonOpts, ct);
    }

    public async Task<byte[]> GetBytesAsync(string ruta)
    {
        var resp = await EjecutarConRenovacionAsync(() => _http.GetAsync(ruta));
        await ValidarRespuestaAsync(resp);
        return await resp.Content.ReadAsByteArrayAsync();
    }

    public async Task<byte[]> PostBytesAsync<TRequest>(string ruta, TRequest body)
    {
        var resp = await EjecutarConRenovacionAsync(() => _http.PostAsJsonAsync(ruta, body));
        await ValidarRespuestaAsync(resp);
        return await resp.Content.ReadAsByteArrayAsync();
    }

    public async Task<TResponse?> PostAsync<TRequest, TResponse>(string ruta, TRequest body)
    {
        var resp = await EjecutarConRenovacionAsync(() => _http.PostAsJsonAsync(ruta, body));
        await ValidarRespuestaAsync(resp);
        return await LeerContenidoAsync<TResponse>(resp);
    }

    public async Task PostAsync<TRequest>(string ruta, TRequest body)
    {
        var resp = await EjecutarConRenovacionAsync(() => _http.PostAsJsonAsync(ruta, body));
        await ValidarRespuestaAsync(resp);
    }

    public async Task PostAsync(string ruta)
    {
        var resp = await EjecutarConRenovacionAsync(() => _http.PostAsync(ruta, null));
        await ValidarRespuestaAsync(resp);
    }

    public async Task<TResponse?> PutAsync<TRequest, TResponse>(string ruta, TRequest body)
    {
        var resp = await EjecutarConRenovacionAsync(() => _http.PutAsJsonAsync(ruta, body));
        await ValidarRespuestaAsync(resp);
        return await LeerContenidoAsync<TResponse>(resp);
    }

    public async Task PutAsync<TRequest>(string ruta, TRequest body)
    {
        var resp = await EjecutarConRenovacionAsync(() => _http.PutAsJsonAsync(ruta, body));
        await ValidarRespuestaAsync(resp);
    }

    public async Task DeleteAsync(string ruta)
    {
        var resp = await EjecutarConRenovacionAsync(() => _http.DeleteAsync(ruta));
        await ValidarRespuestaAsync(resp);
    }

    public async Task<TResponse?> PatchAsync<TRequest, TResponse>(string ruta, TRequest body)
    {
        var resp = await EjecutarConRenovacionAsync(() => _http.PatchAsJsonAsync(ruta, body));
        await ValidarRespuestaAsync(resp);
        return await LeerContenidoAsync<TResponse>(resp);
    }

    public async Task PatchAsync(string ruta)
    {
        var resp = await EjecutarConRenovacionAsync(() => _http.PatchAsync(ruta, null));
        await ValidarRespuestaAsync(resp);
    }

    public async Task<TResponse?> PostMultipartAsync<TResponse>(string ruta, MultipartFormDataContent content)
    {
        var resp = await EjecutarConRenovacionAsync(() => _http.PostAsync(ruta, content));
        await ValidarRespuestaAsync(resp);
        return await LeerContenidoAsync<TResponse>(resp);
    }

    // Ejecuta la peticion. Si devuelve 401, intenta renovar con refresh token y reintenta una vez.
    private async Task<HttpResponseMessage> EjecutarConRenovacionAsync(Func<Task<HttpResponseMessage>> operacion)
    {
        await AgregarTokenAsync();
        var resp = await operacion();

        if (resp.StatusCode == HttpStatusCode.Unauthorized && await RenovarConRefreshAsync())
        {
            await AgregarTokenAsync();
            resp = await operacion();
        }

        return resp;
    }

    // Algunos endpoints (ej. PUT de actualizacion) responden 204/200 sin cuerpo.
    // ReadFromJsonAsync lanza JsonException ante un body vacio, asi que primero
    // verificamos si hay contenido antes de intentar deserializar.
    private static async Task<T?> LeerContenidoAsync<T>(HttpResponseMessage respuesta)
    {
        if (respuesta.StatusCode == HttpStatusCode.NoContent)
            return default;

        var contenido = await respuesta.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(contenido))
            return default;

        return JsonSerializer.Deserialize<T>(contenido, _jsonOpts);
    }

    private async Task AgregarTokenAsync()
    {
        // Renovar proactivamente si quedan menos de 5 minutos (token aun valido)
        if (_authState.EstaLogueado &&
            _authState.ExpiraEn.HasValue &&
            (_authState.ExpiraEn.Value - DateTime.UtcNow) < TimeSpan.FromMinutes(5))
        {
            await RenovarSiPosibleAsync();
        }

        var token = await _authState.ObtenerTokenAsync();
        _http.DefaultRequestHeaders.Authorization =
            string.IsNullOrEmpty(token) ? null : new AuthenticationHeaderValue("Bearer", token);
    }

    // Renueva usando el access token actual (aun valido, llamada proactiva).
    // SemaphoreSlim evita que peticiones concurrentes llamen renovar varias veces.
    private async Task RenovarSiPosibleAsync()
    {
        if (!await _renovarLock.WaitAsync(0)) return;
        try
        {
            var tokenActual = _authState.Token;
            if (string.IsNullOrEmpty(tokenActual)) return;

            _http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", tokenActual);

            var resp = await _http.PostAsync("api/auth/renovar", null);
            if (resp.IsSuccessStatusCode)
            {
                var renovar = await resp.Content.ReadFromJsonAsync<RenovarResponse>(_jsonOpts);
                if (renovar is not null)
                    await _authState.ActualizarTokenAsync(renovar.AccessToken, renovar.RefreshToken, renovar.ExpiraEn);
            }
        }
        catch { /* Si falla, la siguiente peticion manejara el 401 normalmente */ }
        finally { _renovarLock.Release(); }
    }

    // Renueva usando el refresh token (acceso expirado, llamada reactiva desde ValidarRespuestaAsync).
    // Devuelve true si logro renovar.
    private async Task<bool> RenovarConRefreshAsync()
    {
        var refreshToken = _authState.RefreshToken;
        if (string.IsNullOrEmpty(refreshToken)) return false;

        if (!await _renovarLock.WaitAsync(0)) return true; // otro hilo ya renueva
        try
        {
            var resp = await _http.PostAsJsonAsync("api/auth/renovar-con-refresh",
                new { RefreshToken = refreshToken });

            if (!resp.IsSuccessStatusCode) return false;

            var renovar = await resp.Content.ReadFromJsonAsync<RenovarResponse>(_jsonOpts);
            if (renovar is null) return false;

            await _authState.ActualizarTokenAsync(renovar.AccessToken, renovar.RefreshToken, renovar.ExpiraEn);
            return true;
        }
        catch { return false; }
        finally { _renovarLock.Release(); }
    }

    private async Task ValidarRespuestaAsync(HttpResponseMessage respuesta)
    {
        if (respuesta.IsSuccessStatusCode) return;

        // Sesion expirada: limpiar estado y redirigir al login
        if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
        {
            await _authState.CerrarSesionAsync();
            _navegacion.NavigateTo("/login", forceLoad: true);
            throw new HttpRequestException("La sesion ha expirado. Por favor inicia sesion nuevamente.");
        }

        // Leer el mensaje de negocio que devuelve ExceptionHandlingMiddleware
        string mensaje;
        try
        {
            var error = await respuesta.Content.ReadFromJsonAsync<ErrorDto>(_jsonOpts);
            mensaje = error?.Error ?? respuesta.ReasonPhrase ?? "Error desconocido.";
        }
        catch
        {
            mensaje = respuesta.ReasonPhrase ?? "Error desconocido.";
        }

        throw new HttpRequestException(mensaje, inner: null, statusCode: respuesta.StatusCode);
    }
}
