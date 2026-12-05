local root = app.params.root
local function open(name)
  return Sprite{fromFile=root.."/ArtSource/"..name..".aseprite"}
end

local infantry = open("DivineWar_Soldier_LowPoly_Motion")
local specialists = open("DivineWar_Specialists_8Dir")
local motion = Sprite(80, 88, ColorMode.RGB)
local bodyLayer = motion.layers[1]
bodyLayer.name = "Walking body"
local outfitLayer = motion:newLayer()
outfitLayer.name = "Specialist outfit"
local weaponLayer = motion:newLayer()
weaponLayer.name = "Hammer"
local sheet = Image(32 * 80, 19 * 88, ColorMode.RGB)

local function draw(target, cel, x, y)
  if cel then target:drawImage(cel.image, cel.position + Point(x, y)) end
end

local function drawHammer(target, cel, x, y, angle)
  if not cel then return end
  local src = cel.image
  local bounds = src:shrinkBounds(0)
  local px = bounds.x + bounds.width * .5
  local py = bounds.y + bounds.height * .76
  local c, s = math.cos(angle), math.sin(angle)
  for dy = 0, target.height - 1 do
    for dx = 0, target.width - 1 do
      local lx, ly = dx - cel.position.x - x - px, dy - cel.position.y - y - py
      local sx = math.floor(px + lx * c + ly * s + .5)
      local sy = math.floor(py - lx * s + ly * c + .5)
      if sx >= 0 and sx < src.width and sy >= 0 and sy < src.height then
        local color = src:getPixel(sx, sy)
        if app.pixelColor.rgbaA(color) > 0 then target:drawPixel(dx, dy, color) end
      end
    end
  end
end

local attackReach = {0, -2, -3, 1, 3, 1}
local hammerSwing = {0, -.35, -.70, .90, .55, .16}
local durations = {.30, .30, .30, .30, .10, .10, .10, .10, .10, .10,
                   .08, .08, .08, .08, .08, .08, .08, .08, .08}
local directions = {"E", "SE", "S", "SW", "W", "NW", "N", "NE"}

for variant = 0, 31 do
  local archer = variant >= 16
  local direction = variant % 8
  local facingX = math.cos(direction * math.pi / 4)
  local facingY = math.sin(direction * math.pi / 4)
  local staticFrame = variant + 1
  local first = (variant % 16) * 19 + 1
  local restingHead = infantry.layers[3]:cel(first).image:shrinkBounds(0).y
  for frame = 1, 19 do
    local index = variant * 19 + frame
    if index > 1 then motion:newEmptyFrame() end
    motion.frames[index].duration = durations[frame]
    local body = Image(motion.spec)
    local outfit = Image(motion.spec)
    local weapon = Image(motion.spec)
    local soldierFrame = first + frame - 1
    local bob = infantry.layers[3]:cel(soldierFrame).image:shrinkBounds(0).y - restingHead
    local reach = attackReach[frame - 10] or 0
    if archer then reach = -math.abs(reach) end
    if frame >= 17 then reach = frame == 18 and -4 or -2 end
    local x = math.floor(facingX * reach + .5)
    local y = 8 + bob + math.floor(facingY * reach * .45 + .5)

    draw(body, infantry.layers[2]:cel(soldierFrame), 0, 0)
    if archer then
      local original = specialists.layers[1]:cel(staticFrame)
      local upper = Image(original.image, Rectangle(0, 0, 80, 49))
      outfit:drawImage(upper, original.position + Point(x, y))
    end
    draw(outfit, specialists.layers[2]:cel(staticFrame), x, y)
    if not archer then
      draw(outfit, specialists.layers[4]:cel(staticFrame), x, y)
      draw(outfit, specialists.layers[5]:cel(staticFrame), x, y)
      local sign = facingX < -.1 and -1 or 1
      local angle = hammerSwing[frame - 10] or (frame >= 5 and frame <= 10 and math.sin((frame - 5) * math.pi / 3) * .13 or 0)
      drawHammer(weapon, specialists.layers[3]:cel(staticFrame), x, y, sign * angle)
    end

    motion:newCel(bodyLayer, index, body)
    motion:newCel(outfitLayer, index, outfit)
    if not archer then motion:newCel(weaponLayer, index, weapon) end
    body:drawImage(outfit)
    body:drawImage(weapon)
    sheet:drawImage(body, Point(variant * 80, (frame - 1) * 88))
  end
end

for variant = 0, 31 do
  local archer = variant >= 16
  local direction = variant % 8
  for _, action in ipairs({{"Idle", 1, 4}, {"Walk", 5, 10}, {"Attack", 11, 16}, {"Hit", 17, 19}}) do
    local tag = motion:newTag(variant * 19 + action[2], variant * 19 + action[3])
    tag.name = (archer and "Archer " or "Bruiser ") .. (variant % 16 < 8 and "Teal " or "Red ")
      .. directions[direction + 1] .. " " .. action[1]
  end
end

motion:saveAs(root.."/ArtSource/DivineWar_Specialists_Motion.aseprite")
sheet:saveAs(root.."/Assets/DivineWar/Resources/Buildings/specialist_motion.png")
