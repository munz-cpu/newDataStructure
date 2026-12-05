local root = app.params.root
local size, columns, rows, variants = 24, 16, 16, 3
local width, height = size * columns, size * rows * variants
local atlas = Sprite(width, height, ColorMode.RGB)
local grassLayer = atlas.layers[1]
grassLayer.name = "Existing grass textures"
local dirtLayer = atlas:newLayer()
dirtLayer.name = "Irregular dirt edges"
local grass = Image(atlas.spec)
local dirt = Image(atlas.spec)
local neighbors = {{0,-1}, {1,0}, {0,1}, {-1,0}, {1,-1}, {1,1}, {-1,1}, {-1,-1}}

local function tile(name)
  return Image{fromFile=root.."/Assets/DivineWar/Art/Tiles/"..name..".png"}
end

local function mix(a, b, weight)
  local pc = app.pixelColor
  local function channel(x, y) return math.floor(x + (y - x) * weight + .5) end
  return pc.rgba(channel(pc.rgbaR(a), pc.rgbaR(b)),
                 channel(pc.rgbaG(a), pc.rgbaG(b)),
                 channel(pc.rgbaB(a), pc.rgbaB(b)), 255)
end

local soil = tile("ground_4_1")
for variant = 0, variants - 1 do
  local lawn = tile("ground_"..(variant + 1).."_1")
  for mask = 0, 255 do
    local left = (mask % columns) * size
    local top = (math.floor(mask / columns) + variant * rows) * size
    grass:drawImage(lawn, Point(left, top))
    local adjacent = {}
    for bit, offset in ipairs(neighbors) do
      if mask & (1 << (bit - 1)) ~= 0 then adjacent[#adjacent + 1] = offset end
    end
    for y = 0, size - 1 do
      for x = 0, size - 1 do
        local distance = math.huge
        for _, cell in ipairs(adjacent) do
          local dx = math.max(cell[1] * size - x - .5, x + .5 - (cell[1] + 1) * size, 0)
          local dy = math.max(cell[2] * size - y - .5, y + .5 - (cell[2] + 1) * size, 0)
          distance = math.min(distance, math.sqrt(dx * dx + dy * dy))
        end
        local phaseX, phaseY = (x + .5) * math.pi / 12, (y + .5) * math.pi / 12
        local edge = 4.2 + 1.1 * math.cos(phaseX + phaseY) + .95 * math.sin(2 * phaseX - phaseY)
        local fleck = ((x * 7 + y * 11 + variant) % 13) / 13
        if distance <= edge + (fleck > .68 and 1 or 0) then
          local weight = distance < edge - 1 and 1 or (fleck > .46 and .72 or .38)
          dirt:drawPixel(left + x, top + y, mix(lawn:getPixel(x, y), soil:getPixel(x, y), weight))
        end
      end
    end
  end
end
atlas:newCel(grassLayer, 1, grass)
atlas:newCel(dirtLayer, 1, dirt)
atlas:saveAs(root.."/ArtSource/DivineWar_Grass_Dirt_Edges.aseprite")
local merged = Image(atlas.spec)
merged:drawSprite(atlas, 1)
merged:saveAs(root.."/Assets/DivineWar/Resources/grass-dirt-edges.png")

if app.params.preview then
  local map = {"..##....", "..####..", ".....##.", ".######.", ".###....", "..#....."}
  local preview = Image(8 * size, #map * size, ColorMode.RGB)
  local function isDirt(x, y) return map[y] and map[y]:sub(x, x) == "#" and x > 0 end
  for y, row in ipairs(map) do
    for x = 1, #row do
      local image = soil
      if not isDirt(x, y) then
        local mask = 0
        for bit, offset in ipairs(neighbors) do
          if isDirt(x + offset[1], y + offset[2]) then mask = mask | (1 << (bit - 1)) end
        end
        image = Image(merged, Rectangle(mask % 16 * size, (math.floor(mask / 16) + (x + y) % 3 * 16) * size, size, size))
      end
      preview:drawImage(image, Point((x - 1) * size, (y - 1) * size))
    end
  end
  preview:resize(preview.width * 3, preview.height * 3)
  preview:saveAs(app.params.preview)
end
