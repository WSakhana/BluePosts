local ADDON_NAME, ns = ...

-- The rest of the UI names what a frame is (its role) and what happens to it (its state).
-- The active theme decides how that looks, so a theme never changes frames, scripts or data.
local Theme = {}
ns.Theme = Theme

local DEFAULT_THEME = "BLUEPOSTS"

local FLAT = {
    bgFile = "Interface\\Buttons\\WHITE8x8",
    edgeFile = "Interface\\Buttons\\WHITE8x8",
    edgeSize = 1.2,
}

-- A color is a palette key or an { r, g, b, a } table.
local function State(background, border, borderAlpha, text)
    return { background = background, border = border, borderAlpha = borderAlpha, text = text }
end

local themes = {}

themes.BLUEPOSTS = {
    label = "BluePosts",
    palette = {
        bg = { 0.10, 0.10, 0.10, 0.85 },
        panel = { 0.07, 0.07, 0.08, 0.88 },
        rail = { 0.055, 0.055, 0.065, 0.92 },
        void = { 0.28, 0.08, 0.45, 0.95 },
        voidSoft = { 0.18, 0.06, 0.30, 0.55 },
        gold = { 1.00, 0.78, 0.34, 1.00 },
        blue = { 0.00, 0.70, 1.00, 1.00 },
        text = { 0.88, 0.88, 0.86, 1.00 },
        muted = { 0.62, 0.62, 0.64, 1.00 },
        input = { 0.92, 0.92, 0.92, 1.00 },
        category = { 0.80, 0.68, 0.95, 1.00 },
        track = { 0.09, 0.09, 0.11, 0.98 },
        thumb = { 1.00, 0.78, 0.34, 0.95 },
    },
    roles = {
        window = { backdrop = FLAT, normal = State("bg", "void", 0.95) },
        panel = { backdrop = FLAT, normal = State("panel", "void", 0.95) },
        rail = { backdrop = FLAT, normal = State("rail", "void", 0.95) },
        inset = { backdrop = FLAT, normal = State({ 0.055, 0.055, 0.065, 0.96 }, "void", 0.82) },
        home = { backdrop = FLAT, normal = State({ 0.045, 0.045, 0.055, 0.74 }, "void", 0.48) },
        footer = { backdrop = FLAT, normal = State({ 0.035, 0.035, 0.045, 0.70 }, "void", 0.42) },
        popup = { backdrop = FLAT, normal = State({ 0.06, 0.06, 0.07, 0.98 }, "void", 1) },
        image = { backdrop = FLAT, normal = State({ 0.03, 0.03, 0.04, 0.88 }, "void", 0.70) },
        icon = { backdrop = FLAT, normal = State({ 0.08, 0.08, 0.09, 0.95 }, "gold", 0.36) },
        toastIcon = { backdrop = FLAT, normal = State({ 0.08, 0.08, 0.09, 0.96 }, "gold", 0.30) },
        badge = { backdrop = FLAT, normal = State({ 0.18, 0.12, 0.02, 0.95 }, "gold", 0.88) },
        slider = { backdrop = FLAT, normal = State({ 0.04, 0.04, 0.05, 0.95 }, "void", 0.70) },
        button = {
            backdrop = FLAT,
            normal = State({ 0.11, 0.11, 0.13, 0.85 }, "void", 0.70, "text"),
            hover = State({ 0.16, 0.12, 0.20, 0.95 }, "gold", 0.95, "text"),
            active = State({ 0.20, 0.13, 0.24, 0.95 }, "gold", 0.95, "text"),
        },
        actionButton = {
            backdrop = FLAT,
            normal = State({ 0.11, 0.11, 0.13, 0.85 }, "void", 0.70, "text"),
            hover = State({ 0.16, 0.12, 0.20, 0.96 }, "gold", 0.95, "text"),
            primary = State({ 0.11, 0.12, 0.15, 0.96 }, "blue", 0.88, "text"),
        },
        iconButton = {
            backdrop = FLAT,
            normal = State({ 0.11, 0.11, 0.13, 0.85 }, "void", 0.70),
            hover = State({ 0.16, 0.12, 0.20, 0.95 }, "gold", 0.95),
            active = State({ 0.20, 0.13, 0.24, 0.95 }, "gold", 0.95),
        },
        row = {
            backdrop = FLAT,
            normal = State({ 0.075, 0.075, 0.085, 0.82 }, { 0.16, 0.08, 0.24, 0.70 }),
            hover = State({ 0.12, 0.10, 0.14, 0.95 }, "void", 1),
            active = State({ 0.18, 0.11, 0.22, 0.96 }, "gold", 0.85),
        },
        card = {
            backdrop = FLAT,
            normal = State({ 0.065, 0.065, 0.076, 0.92 }, "void", 0.64),
            hover = State({ 0.10, 0.08, 0.12, 0.96 }, "gold", 0.88),
        },
        checkbox = {
            backdrop = FLAT,
            normal = State({ 0.04, 0.04, 0.05, 0.95 }, "void", 0.70),
            active = State({ 0.09, 0.15, 0.18, 0.95 }, "blue", 0.95),
        },
        toast = {
            backdrop = FLAT,
            normal = State({ 0.04, 0.045, 0.06, 0.97 }, "blue", 0.88),
            hover = State({ 0.04, 0.045, 0.06, 0.97 }, "gold", 1),
            rest = State({ 0.04, 0.045, 0.06, 0.97 }, "blue", 0.95),
        },
    },
}

-- The active palette. Its colors are updated in place, so every reference to one stays valid.
local palette = {}
ns.THEME = palette

local activeTheme

-- Everything painted so far, to repaint it when the theme changes.
local weakKeys = { __mode = "k" }
local skins = setmetatable({}, weakKeys)
local texts = setmetatable({}, weakKeys)
local fills = setmetatable({}, weakKeys)

local function GetColor(color)
    return type(color) == "string" and palette[color] or color
end

local function PaintText(region, color)
    region:SetTextColor(color[1], color[2], color[3], color[4] or 1)
end

local function PaintFill(texture, fill)
    local color = GetColor(fill.color)
    local alpha = fill.alpha or color[4] or 1
    if fill.tint then
        texture:SetVertexColor(color[1], color[2], color[3], alpha)
    else
        texture:SetColorTexture(color[1], color[2], color[3], alpha)
    end
end

local function PaintSkin(frame, skin)
    local role = activeTheme.roles[skin.role]
    local state = role[skin.state] or role.normal

    frame:SetBackdrop(role.backdrop)
    local background = GetColor(state.background)
    frame:SetBackdropColor(background[1], background[2], background[3], background[4] or 1)
    local border = GetColor(state.border)
    frame:SetBackdropBorderColor(border[1], border[2], border[3], state.borderAlpha or border[4] or 1)

    if state.text and frame.text then
        Theme.SetTextColor(frame.text, GetColor(state.text))
    end
end

-- The frame must inherit BackdropTemplate.
function Theme.Skin(frame, role, state)
    local skin = skins[frame]
    if not skin then
        skin = {}
        skins[frame] = skin
    end
    skin.role = role
    skin.state = state or "normal"
    PaintSkin(frame, skin)
end

function Theme.SetTextColor(region, color)
    texts[region] = color
    PaintText(region, color)
end

local function SetFill(texture, color, alpha, tint)
    local fill = fills[texture]
    if not fill then
        fill = {}
        fills[texture] = fill
    end
    fill.color = color
    fill.alpha = alpha
    fill.tint = tint
    PaintFill(texture, fill)
end

function Theme.Fill(texture, color, alpha)
    SetFill(texture, color, alpha, false)
end

-- Same as Fill, for a texture that keeps its own image.
function Theme.Tint(texture, color, alpha)
    SetFill(texture, color, alpha, true)
end

function Theme.Normalize(key)
    key = tostring(key or ""):upper()
    return themes[key] and key or DEFAULT_THEME
end

local function LoadPalette(source)
    for name, color in pairs(source) do
        local target = palette[name] or {}
        palette[name] = target
        for index = 1, 4 do
            target[index] = color[index]
        end
    end
end

function Theme.Apply(key)
    activeTheme = themes[Theme.Normalize(key)]
    LoadPalette(activeTheme.palette)

    for region, color in pairs(texts) do
        PaintText(region, color)
    end
    for texture, fill in pairs(fills) do
        PaintFill(texture, fill)
    end
    for frame, skin in pairs(skins) do
        PaintSkin(frame, skin)
    end
end

Theme.Apply(DEFAULT_THEME)
