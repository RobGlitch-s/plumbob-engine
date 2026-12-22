from pathlib import Path
import math
from PIL import Image


def principal_axis(points: list[tuple[float, float]]) -> float:
    count = len(points)
    mean_x = sum(x for x, y in points) / count
    mean_y = sum(y for x, y in points) / count
    xx = sum((x - mean_x) ** 2 for x, y in points)
    yy = sum((y - mean_y) ** 2 for x, y in points)
    xy = sum((x - mean_x) * (y - mean_y) for x, y in points)
    return 0.5 * math.atan2(2 * xy, xx - yy)


def check_road_markings(directory: Path) -> str | None:
    for rotation in range(4):
        image = Image.open(directory / f"lot-surroundings-{rotation}.png").convert("RGB")
        image.thumbnail((1280, 958))
        width, height = image.size
        points = set()
        for y in range(int(height * 0.87)):
            for x in range(width):
                red, green, blue = image.getpixel((x, y))
                if red > 30 and 0.65 * red < green < 0.9 * red and blue < 0.24 * red:
                    points.add((x, y))
        stripes = []
        while points:
            point = points.pop()
            part = [point]
            pending = [point]
            while pending:
                x, y = pending.pop()
                for dx, dy in ((-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1)):
                    neighbor = (x + dx, y + dy)
                    if neighbor in points:
                        points.remove(neighbor)
                        part.append(neighbor)
                        pending.append(neighbor)
            if len(part) >= 8 and not any(
                0 <= x + dx < width
                and 0 <= y + dy < height
                and image.getpixel((x + dx, y + dy))[0] > 180
                and image.getpixel((x + dx, y + dy))[1] < 30
                for x, y in part
                for dx, dy in ((-2, 0), (-1, 0), (1, 0), (2, 0), (0, -1), (0, 1))
            ):
                stripes.append(part)
        if len(stripes) < 4:
            return f"camera {rotation}: fewer than four visible yellow road dashes"
        centers = [(sum(x for x, y in stripe) / len(stripe), sum(y for x, y in stripe) / len(stripe))
                   for stripe in stripes]
        road_axis = principal_axis(centers)
        angles = sorted(math.degrees(math.acos(min(1, abs(math.cos(principal_axis(stripe) - road_axis)))))
                        for stripe in stripes)
        median = angles[len(angles) // 2]
        if median > 10:
            return f"camera {rotation}: yellow dashes cross the road ({median:.1f} degrees; limit 10)"
    return None
