using MudBlazor;

namespace NexoWeb.Components;

public static class NexoTheme
{
    public static readonly MudTheme Theme = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary             = "#2563EB",
            PrimaryContrastText = "#FFFFFF",
            PrimaryDarken       = "#1D4ED8",
            PrimaryLighten      = "#EFF6FF",

            Secondary           = "#6B6B8A",
            SecondaryContrastText = "#FFFFFF",
            Info                = "#2563EB",
            Success             = "#16A34A",
            Warning             = "#D97706",
            Error               = "#DC2626",

            // Dec 2026: acento cambiado a azul (#2563EB), border-radius 4px global
            Background          = "#ECECF3",
            Surface             = "#FAFBFD",

            AppbarBackground    = "#FAFBFD",
            AppbarText          = "#1A1C2E",

            DrawerBackground    = "#13131F",
            DrawerText          = "#9B9BB4",
            DrawerIcon          = "#6B6B8A",

            TextPrimary         = "#1A1C2E",
            TextSecondary       = "#6B6B8A",
            TextDisabled        = "#B0B0C8",

            LinesDefault        = "#E8E9EF",
            LinesInputs         = "#D1D5E8",
            TableLines          = "#EEEEF5",
            TableHover          = "#EFF6FF",
            Divider             = "#E8E9EF",

            OverlayDark         = "rgba(26, 28, 46, 0.5)",
            OverlayLight        = "rgba(26, 28, 46, 0.04)",
            ActionDefault       = "#6B6B8A",
        },
        PaletteDark = new PaletteDark
        {
            Primary             = "#3B82F6",
            PrimaryContrastText = "#FFFFFF",
            PrimaryDarken       = "#2563EB",
            PrimaryLighten      = "#1E3A5F",

            Secondary           = "#94A3B8",
            Info                = "#3B82F6",
            Success             = "#16A34A",
            Warning             = "#D97706",
            Error               = "#DC2626",

            Background          = "#0F1117",
            Surface             = "#1A1D27",

            AppbarBackground    = "#1A1D27",
            AppbarText          = "#F1F5F9",

            DrawerBackground    = "#0F1117",
            DrawerText          = "#94A3B8",
            DrawerIcon          = "#64748B",

            TextPrimary         = "#F1F5F9",
            TextSecondary       = "#94A3B8",
            TextDisabled        = "#475569",

            LinesDefault        = "#2D3148",
            LinesInputs         = "#3D4166",
            TableLines          = "#2D3148",
            TableHover          = "#1E3A5F",
            Divider             = "#2D3148",

            OverlayDark         = "rgba(0, 0, 0, 0.6)",
            OverlayLight        = "rgba(255, 255, 255, 0.04)",
            ActionDefault       = "#64748B",
        },
        // Tipografía y border-radius se gestionan en app.css:
        // --n-font = 'Inter' (ya aplicado a * vía CSS)
        // --n-radius = 4px (ya aplicado a .mud-paper vía CSS)
    };
}
