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

-- Every texture below ships with all supported clients (Retail, Forever and Classic).
local ROCK = {
    bgFile = "Interface\\FrameGeneral\\UI-Background-Rock",
    tile = true,
    tileSize = 256,
    insets = { left = 6, right = 2, top = 3, bottom = 2 },
}

local MARBLE = {
    bgFile = "Interface\\FrameGeneral\\UI-Background-Marble",
    tile = true,
    tileSize = 256,
    insets = { left = 2, right = 2, top = 2, bottom = 2 },
}

local DIALOG = {
    bgFile = "Interface\\DialogFrame\\UI-DialogBox-Background-Dark",
    edgeFile = "Interface\\DialogFrame\\UI-DialogBox-Border",
    tile = true,
    tileEdge = true,
    tileSize = 32,
    edgeSize = 32,
    insets = { left = 11, right = 12, top = 12, bottom = 11 },
}

local GOLD_DIALOG = {
    bgFile = "Interface\\DialogFrame\\UI-DialogBox-Background-Dark",
    edgeFile = "Interface\\DialogFrame\\UI-DialogBox-Gold-Border",
    tile = true,
    tileEdge = true,
    tileSize = 32,
    edgeSize = 24,
    insets = { left = 8, right = 9, top = 9, bottom = 8 },
}

local TOOLTIP = {
    bgFile = "Interface\\Buttons\\WHITE8x8",
    edgeFile = "Interface\\Tooltips\\UI-Tooltip-Border",
    tileEdge = true,
    edgeSize = 12,
    insets = { left = 3, right = 3, top = 3, bottom = 3 },
}

local SLIDER = {
    bgFile = "Interface\\Buttons\\UI-SliderBar-Background",
    edgeFile = "Interface\\Buttons\\UI-SliderBar-Border",
    tile = true,
    tileEdge = true,
    tileSize = 8,
    edgeSize = 8,
    insets = { left = 3, right = 3, top = 6, bottom = 6 },
}

-- The image has wide transparent margins, so it is drawn larger than its frame.
local CHECKBOX = {
    bgFile = "Interface\\Buttons\\UI-CheckBox-Up",
    insets = { left = -4, right = -4, top = -4, bottom = -4 },
}

local BUTTON_UP = "Interface\\Buttons\\UI-Panel-Button-Up"
local BUTTON_DOWN = "Interface\\Buttons\\UI-Panel-Button-Down"
local BUTTON_HIGHLIGHT = "Interface\\Buttons\\UI-Panel-Button-Highlight"

-- A color is a palette key or an { r, g, b, a } table.
local function State(background, border, borderAlpha, text)
    return { background = background, border = border, borderAlpha = borderAlpha, text = text }
end

local WHITE = { 1, 1, 1, 1 }

-- The game's own red button.
local function RedButton()
    return {
        redButton = true,
        normal = { texture = BUTTON_UP, text = "gold" },
        hover = { texture = BUTTON_UP, text = WHITE },
        active = { texture = BUTTON_DOWN, text = WHITE, glow = true },
        primary = { texture = BUTTON_UP, text = WHITE },
    }
end

-- Roles that Modern and Classic draw the same way.
local function GameRoles(overrides)
    local roles = {
        inset = { backdrop = TOOLTIP, normal = State({ 0.03, 0.03, 0.03, 0.90 }, "edge") },
        home = { backdrop = TOOLTIP, normal = State({ 0.03, 0.03, 0.03, 0.60 }, "edge") },
        footer = { backdrop = TOOLTIP, normal = State({ 0.02, 0.02, 0.02, 0.60 }, "edge", 0.70) },
        menu = { backdrop = TOOLTIP, normal = State({ 0.04, 0.04, 0.04, 0.98 }, "edge") },
        image = { backdrop = TOOLTIP, normal = State({ 0.02, 0.02, 0.02, 0.90 }, "edge") },
        icon = { backdrop = TOOLTIP, normal = State({ 0.05, 0.05, 0.05, 0.95 }, "gold", 0.70) },
        toastIcon = { backdrop = TOOLTIP, normal = State({ 0.05, 0.05, 0.05, 0.95 }, "gold", 0.70) },
        badge = { backdrop = FLAT, normal = State({ 0.20, 0.14, 0.02, 0.95 }, "gold", 0.88) },
        slider = { backdrop = SLIDER, normal = State(WHITE, WHITE) },
        checkbox = { backdrop = CHECKBOX, normal = State(WHITE, WHITE) },
        button = RedButton(),
        actionButton = RedButton(),
        iconButton = {
            backdrop = FLAT,
            normal = State({ 0.06, 0.05, 0.04, 0.90 }, "edge"),
            hover = State({ 0.18, 0.14, 0.06, 0.95 }, "gold", 0.95),
            active = State({ 0.26, 0.19, 0.05, 0.95 }, "gold", 0.95),
        },
        row = {
            backdrop = TOOLTIP,
            normal = State({ 0.05, 0.05, 0.05, 0.80 }, "edge", 0.75),
            hover = State({ 0.13, 0.11, 0.07, 0.90 }, "gold", 0.60),
            active = State({ 0.24, 0.17, 0.04, 0.92 }, "gold", 1),
        },
        card = {
            backdrop = TOOLTIP,
            normal = State({ 0.06, 0.06, 0.06, 0.85 }, "edge"),
            hover = State({ 0.13, 0.11, 0.07, 0.92 }, "gold", 0.90),
        },
    }
    for name, role in pairs(overrides) do
        roles[name] = role
    end
    return roles
end

local themes = {}

themes.BLUEPOSTS = {
    label = "BluePosts",
    link = "ff00b4ff",
    layout = {
        titleSize = 22, titleFlags = "OUTLINE", titleX = 18, titleY = -12, subtitleY = -2,
        headerHeight = 54, closeX = -8, closeY = -8, settingsSize = 22,
        left = 14, right = 14, top = 64, bottom = 14,
    },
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
        accent = { 0.00, 0.70, 1.00, 1.00 },
        edge = { 0.28, 0.08, 0.45, 0.95 },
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
        menu = { backdrop = FLAT, normal = State({ 0.06, 0.06, 0.07, 0.98 }, "void", 1) },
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

-- The window frame of the running game: metal on Retail and Forever, stone on Classic.
themes.MODERN = {
    label = "Modern",
    link = "ff71d5ff",
    layout = {
        titleSize = 13, titleFlags = "", titleX = 14, titleY = -5, subtitleY = 0,
        -- The close button is 24 pixels wide on Retail and Forever, 32 with margins on Classic.
        headerHeight = 24, closeX = 1, closeY = 0, wideCloseX = 4, wideCloseY = 4, settingsSize = 18,
        left = 12, right = 9, top = 28, bottom = 9,
    },
    palette = {
        voidSoft = { 0, 0, 0, 0 },
        void = { 0.50, 0.42, 0.26, 0.95 },
        edge = { 0.50, 0.47, 0.42, 1.00 },
        gold = { 1.00, 0.82, 0.00, 1.00 },
        blue = { 0.44, 0.84, 1.00, 1.00 },
        text = { 0.93, 0.92, 0.89, 1.00 },
        muted = { 0.68, 0.66, 0.62, 1.00 },
        input = { 1.00, 1.00, 1.00, 1.00 },
        category = { 0.87, 0.77, 0.55, 1.00 },
        accent = { 0, 0, 0, 0 },
        track = { 0, 0, 0, 0 },
        thumb = { 1.00, 1.00, 1.00, 1.00 },
    },
    roles = GameRoles({
        window = {
            nineSlice = "ButtonFrameTemplateNoPortrait",
            backdrop = ROCK,
            fallback = DIALOG,
            normal = State(WHITE, WHITE),
        },
        panel = {
            nineSlice = "InsetFrameTemplate",
            backdrop = MARBLE,
            fallback = TOOLTIP,
            normal = State({ 0.36, 0.36, 0.38, 1.00 }, "edge"),
        },
        rail = {
            nineSlice = "InsetFrameTemplate",
            backdrop = MARBLE,
            fallback = TOOLTIP,
            normal = State({ 0.36, 0.36, 0.38, 1.00 }, "edge"),
        },
        popup = { backdrop = TOOLTIP, normal = State({ 0.04, 0.04, 0.05, 0.98 }, "edge") },
        toast = {
            backdrop = TOOLTIP,
            normal = State({ 0.04, 0.04, 0.05, 0.97 }, "edge"),
            hover = State({ 0.10, 0.09, 0.06, 0.97 }, "gold", 1),
        },
    }),
}

-- The dialog boxes of the original game.
themes.CLASSIC = {
    label = "Classic",
    link = "ff71d5ff",
    layout = {
        titleSize = 20, titleFlags = "OUTLINE", titleX = 22, titleY = -20, subtitleY = -2,
        headerHeight = 54, closeX = -10, closeY = -12, settingsSize = 22,
        left = 18, right = 18, top = 58, bottom = 17,
    },
    palette = {
        voidSoft = { 0, 0, 0, 0 },
        void = { 0.55, 0.45, 0.20, 0.95 },
        edge = { 0.62, 0.58, 0.50, 1.00 },
        gold = { 1.00, 0.82, 0.00, 1.00 },
        blue = { 0.44, 0.84, 1.00, 1.00 },
        text = { 0.95, 0.93, 0.87, 1.00 },
        muted = { 0.70, 0.66, 0.58, 1.00 },
        input = { 1.00, 1.00, 1.00, 1.00 },
        category = { 0.87, 0.77, 0.55, 1.00 },
        accent = { 0, 0, 0, 0 },
        track = { 0, 0, 0, 0 },
        thumb = { 1.00, 1.00, 1.00, 1.00 },
    },
    roles = GameRoles({
        window = { backdrop = DIALOG, normal = State(WHITE, WHITE) },
        panel = { backdrop = TOOLTIP, normal = State({ 0.02, 0.02, 0.02, 0.78 }, "edge") },
        rail = { backdrop = TOOLTIP, normal = State({ 0.02, 0.02, 0.02, 0.78 }, "edge") },
        popup = { backdrop = GOLD_DIALOG, normal = State(WHITE, WHITE) },
        toast = {
            backdrop = GOLD_DIALOG,
            normal = State(WHITE, WHITE),
            hover = State(WHITE, { 1.00, 0.90, 0.45, 1.00 }),
        },
    }),
}

local THEME_ORDER = { "BLUEPOSTS", "MODERN", "CLASSIC" }

-- The active palette. Its colors are updated in place, so every reference to one stays valid.
local palette = {}
ns.THEME = palette

local activeTheme

-- Everything painted so far, to repaint it when the theme changes.
local weakKeys = { __mode = "k" }
local skins = setmetatable({}, weakKeys)
local texts = setmetatable({}, weakKeys)
local fills = setmetatable({}, weakKeys)
local nineSlices = setmetatable({}, weakKeys)
local redButtons = setmetatable({}, weakKeys)

local function GetColor(color)
    return type(color) == "string" and palette[color] or color
end

local function PaintText(region, color)
    region:SetTextColor(color[1], color[2], color[3], color[4] or 1)
end

local function PaintFill(texture, fill)
    local color = GetColor(fill.color)
    local alpha = fill.alpha or color[4] or 1
    -- A theme hides a decoration by giving its color no opacity.
    if color[4] == 0 then
        alpha = 0
    end
    if fill.tint then
        texture:SetVertexColor(color[1], color[2], color[3], alpha)
    else
        texture:SetColorTexture(color[1], color[2], color[3], alpha)
    end
end

-- Returns false when the client does not have this layout.
local function PaintNineSlice(frame, layoutName)
    local layout = layoutName and NineSliceUtil and NineSliceUtil.GetLayout and NineSliceUtil.GetLayout(layoutName)
    local border = nineSlices[frame]
    if not layout then
        if border then
            border:Hide()
        end
        return false
    end

    -- On its own frame: BackdropTemplate already uses the same piece names on the parent.
    if not border then
        border = CreateFrame("Frame", nil, frame)
        border:SetAllPoints(frame)
        border:SetFrameLevel(frame:GetFrameLevel())
        nineSlices[frame] = border
    end
    if border.layoutName ~= layoutName then
        NineSliceUtil.ApplyLayout(border, layout)
        border.layoutName = layoutName
    end
    border:Show()
    return true
end

local function CreateRedButton(button)
    local art = {}
    for name, coords in pairs({ left = { 0, 0.09375 }, middle = { 0.09375, 0.53125 }, right = { 0.53125, 0.625 } }) do
        art[name] = button:CreateTexture(nil, "BACKGROUND")
        art[name].coords = coords
    end
    art.left:SetPoint("TOPLEFT", button, "TOPLEFT", 0, 0)
    art.left:SetPoint("BOTTOMLEFT", button, "BOTTOMLEFT", 0, 0)
    art.left:SetWidth(12)
    art.right:SetPoint("TOPRIGHT", button, "TOPRIGHT", 0, 0)
    art.right:SetPoint("BOTTOMRIGHT", button, "BOTTOMRIGHT", 0, 0)
    art.right:SetWidth(12)
    art.middle:SetPoint("TOPLEFT", art.left, "TOPRIGHT", 0, 0)
    art.middle:SetPoint("BOTTOMRIGHT", art.right, "BOTTOMLEFT", 0, 0)

    -- The client shows the HIGHLIGHT layer by itself under the cursor.
    for name, layer in pairs({ highlight = "HIGHLIGHT", glow = "BORDER" }) do
        local texture = button:CreateTexture(nil, layer)
        texture:SetAllPoints(button)
        texture:SetTexture(BUTTON_HIGHLIGHT)
        texture:SetTexCoord(0, 0.625, 0, 0.6875)
        texture:SetBlendMode("ADD")
        art[name] = texture
    end
    return art
end

local function PaintRedButton(button, state)
    local art = redButtons[button]
    if not state then
        if art then
            for _, texture in pairs(art) do
                texture:Hide()
            end
        end
        return
    end

    if not art then
        art = CreateRedButton(button)
        redButtons[button] = art
    end
    for _, name in ipairs({ "left", "middle", "right" }) do
        local texture = art[name]
        texture:SetTexture(state.texture)
        texture:SetTexCoord(texture.coords[1], texture.coords[2], 0, 0.6875)
        texture:Show()
    end
    art.highlight:Show()
    art.glow:SetShown(state.glow == true)
end

local function PaintSkin(frame, skin)
    local role = activeTheme.roles[skin.role]
    local state = role[skin.state] or role.normal

    PaintRedButton(frame, role.redButton and state)
    local hasNineSlice = PaintNineSlice(frame, role.nineSlice)
    if role.redButton then
        frame:SetBackdrop(nil)
    else
        local useFallback = role.nineSlice and not hasNineSlice
        frame:SetBackdrop(useFallback and role.fallback or role.backdrop)
        local background = GetColor(state.background)
        frame:SetBackdropColor(background[1], background[2], background[3], background[4] or 1)
        local border = GetColor(state.border)
        frame:SetBackdropBorderColor(border[1], border[2], border[3], state.borderAlpha or border[4] or 1)
    end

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
    return Theme.Find(key) or DEFAULT_THEME
end

function Theme.Find(name)
    name = tostring(name or ""):upper()
    return themes[name] and name or nil
end

function Theme.GetLabel(key)
    return themes[Theme.Normalize(key)].label
end

-- In the format of the settings panel.
function Theme.GetOptions()
    local options = {}
    for _, key in ipairs(THEME_ORDER) do
        options[#options + 1] = { label = themes[key].label, value = key, width = 96 }
    end
    return options
end

function Theme.GetLayout()
    return activeTheme.layout
end

function Theme.GetLinkColor()
    return activeTheme.link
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
    -- A theme only lists the colors it changes.
    LoadPalette(themes[DEFAULT_THEME].palette)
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
