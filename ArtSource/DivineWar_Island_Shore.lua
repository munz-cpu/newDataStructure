local root = app.params.root
local size = 24
local variants = 4
local atlas = Sprite(size * 8, size * 2 * variants, ColorMode.RGB)
local art = Image(atlas.spec)
local rgba = app.pixelColor.rgba
local base = rgba(59, 97, 110, 255)
local shallows = rgba(68, 108, 118, 255)
local lip = rgba(86, 120, 121, 255)
local darkShallows = rgba(63, 102, 114, 255)
local roughOffsets = {0, -1, -1, 1, 0, 1, 1, -1}

for variant = 0, variants - 1 do
for mask = 0, 15 do
  local function water(bit)
    return mask & (1 << bit) ~= 0
  end
  local function landDistance(x, y)
    local count = 0
    local nearestLand, nearestWater = math.huge, math.huge
    for bit, point in ipairs({{0,0}, {1,0}, {1,1}, {0,1}}) do
      local distance = math.abs(x - point[1]) + math.abs(y - point[2])
      if water(bit - 1) then
        count = count + 1
        nearestWater = math.min(nearestWater, distance)
      else
        nearestLand = math.min(nearestLand, distance)
      end
    end
    if count == 1 or mask == 5 or mask == 10 then return .5 - nearestWater end
    if count == 3 then return nearestLand - .5 end
    if mask == 3 then return .5 - y end
    if mask == 6 then return x - .5 end
    if mask == 12 then return y - .5 end
    if mask == 9 then return .5 - x end
    return count == 4 and 1 or -1
  end
  for y = 0, size - 1 do
    for x = 0, size - 1 do
      local distance = landDistance((x + .5) / size, (y + .5) / size)
      local inset = math.min(x, y, size - 1 - x, size - 1 - y)
      local rough = roughOffsets[(math.floor((x + 2 * y) / 4) + variant * 3) % #roughOffsets + 1]
      -- Leave the first two pixels along each tile seam aligned across every variant.
      if inset >= 2 then distance = distance + rough * 1.55 / size end
      if distance > 0 then
        local color = base
        if distance < .055 then color = (inset < 2 or rough >= 0) and lip or shallows
        elseif distance < .18 then color = inset >= 2 and rough < 0 and darkShallows or shallows end
        art:drawPixel(mask % 8 * size + x, (math.floor(mask / 8) + variant * 2) * size + y, color)
      end
    end
  end
end
end

atlas.layers[1].name = "Faceted coast masks (clockwise from NW)"
atlas:newCel(atlas.layers[1], 1, art)
atlas:saveAs(root.."/ArtSource/DivineWar_Island_Shore.aseprite")
art:saveAs(root.."/Assets/DivineWar/Resources/island-shore.png")
