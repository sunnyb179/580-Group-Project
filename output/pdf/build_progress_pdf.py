from pathlib import Path
import argparse
import shutil
import subprocess

from PIL import Image
from pypdf import PdfReader
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4, landscape
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.pdfgen import canvas


OUTPUT_DIR = Path(__file__).resolve().parent
SCREENSHOT_DIR = OUTPUT_DIR / "screenshots"
PDF_PATH = OUTPUT_DIR / "Forest-in-Motion-Intermediate-Progress.pdf"
PREVIEW_PATH = OUTPUT_DIR / "Forest-in-Motion-Intermediate-Progress.png"
SECOND_PREVIEW_PATH = OUTPUT_DIR / "Forest-in-Motion-Intermediate-Progress-page-2.png"

INDEPENDENT_FIGURES = (
    (
        "05-light-day.png",
        "Day lighting",
        "light.unity",
        "Directional sunlight, tree shadows and particle clouds.",
    ),
    (
        "06-light-night.png",
        "Night lighting",
        "light_night_test.unity",
        "Cool directional light, blue ambient light and distance fog.",
    ),
    (
        "07-terrain-water.png",
        "Terrain and water",
        "terrain and water.unity",
        "Seeded hills, a curved creek mesh and bank-aware tree placement.",
    ),
    (
        "08-wind-test.png",
        "Wind and vegetation",
        "wind.unity",
        "A 64 x 64 flow field drives CPU tree motion and leaf flutter.",
    ),
    (
        "01-camera-prototype.png",
        "Camera and frame feedback",
        "CameraTest.unity",
        "An isolated camera-motion and previous-frame feedback test.",
    ),
    (
        "09-forest-walk-prototype.png",
        "Forest exploration",
        "DatamoshForest.unity",
        "Stationary baseline for walking, sprinting and speed-controlled feedback.",
    ),
)

INTEGRATED_FIGURES = (
    (
        "02-night-forest.png",
        "Integrated night environment",
        "",
        "First-person exploration in a night forest beside a creek.",
    ),
    (
        "03-shared-wind.png",
        "Terrain-bound shared wind",
        "",
        "Terrain-following particle trails and arrows show the wind field.",
    ),
    (
        "04-speed-datamoshing.png",
        "Speed-dependent datamoshing",
        "",
        "Frame feedback strengthens as movement speed increases.",
    ),
)

INK = colors.HexColor("#172333")
NAVY = colors.HexColor("#203E61")
MUTED = colors.HexColor("#53606D")
RULE = colors.HexColor("#CDD4DC")


def register_fonts():
    font_dir = Path("C:/Windows/Fonts")
    pdfmetrics.registerFont(TTFont("Report", str(font_dir / "calibri.ttf")))
    pdfmetrics.registerFont(TTFont("Report-Bold", str(font_dir / "calibrib.ttf")))


def draw_text(pdf, x, y, text, size, font="Report", color=INK):
    pdf.setFillColor(color)
    pdf.setFont(font, size)
    pdf.drawString(x, y, text)


def draw_paragraph(pdf, x, y, text, width, size=9, leading=11, color=MUTED):
    lines = []
    current = ""
    for word in text.split():
        candidate = f"{current} {word}".strip()
        if current and pdfmetrics.stringWidth(candidate, "Report", size) > width:
            lines.append(current)
            current = word
        else:
            current = candidate
    if current:
        lines.append(current)
    for line in lines:
        draw_text(pdf, x, y, line, size, color=color)
        y -= leading
    return y


def draw_figure(pdf, x, top, width, image_height, figure):
    filename, title, scene, caption = figure
    path = SCREENSHOT_DIR / filename
    with Image.open(path) as source:
        image_width, source_height = source.size
        if image_width < 1000 or source_height < 500:
            raise ValueError(f"Screenshot is too small for this layout: {path.name}")
        scale = min(width / image_width, image_height / source_height)
        placed_width = image_width * scale
        placed_height = source_height * scale

    left = x + (width - placed_width) / 2
    bottom = top - image_height + (image_height - placed_height) / 2
    pdf.drawImage(str(path), left, bottom, placed_width, placed_height)
    pdf.setStrokeColor(RULE)
    pdf.setLineWidth(0.35)
    pdf.rect(left, bottom, placed_width, placed_height, stroke=1, fill=0)

    draw_text(pdf, x, top - image_height - 14, title, 10.5, "Report-Bold")
    caption_y = top - image_height - 26
    if scene:
        draw_text(pdf, x, caption_y, scene, 8.6, color=NAVY)
        caption_y -= 12
    draw_paragraph(pdf, x, caption_y, caption, width)


def draw_header(pdf, left, right, subtitle):
    draw_text(pdf, left, 558, "Forest in Motion", 25, "Report-Bold", NAVY)
    draw_text(pdf, left, 539, subtitle, 11, color=MUTED)
    pdf.setFillColor(INK)
    pdf.setFont("Report-Bold", 10)
    pdf.drawRightString(right, 557, "USC CSCI 580")
    pdf.setFillColor(MUTED)
    pdf.setFont("Report", 9.5)
    pdf.drawRightString(right, 542, "November 21, 2026")


def draw_footer(pdf, left, right, page_number, note):
    pdf.setStrokeColor(RULE)
    pdf.setLineWidth(0.6)
    pdf.line(left, 43, right, 43)
    draw_text(pdf, left, 27, note, 8.5, color=MUTED)
    pdf.setFillColor(MUTED)
    pdf.setFont("Report", 8.5)
    pdf.drawRightString(right, 27, f"{page_number} / 2")


def draw_integration_notes(pdf, x, top, width):
    draw_text(pdf, x, top - 13, "Integration progress", 14, "Report-Bold", NAVY)
    draw_text(pdf, x, top - 30, "ForestDemo.unity", 9.5, color=MUTED)
    y = top - 54
    sections = (
        (
            "Terrain and lighting",
            "Procedural creek terrain and the tuned night-lighting setup are combined in one playable scene.",
        ),
        (
            "Shared wind",
            "81 trees sample one terrain-bound 2D wind field. Particle trails and arrows follow the landscape.",
        ),
        (
            "Movement and feedback",
            "Walking and sprinting control the strength of the previous-frame feedback effect.",
        ),
        (
            "Performance check",
            "CPU mesh animation uses a bounded update budget. In one same-view Unity Editor test with trails and arrows, mean frame time fell from 107 ms to 33 ms.",
        ),
    )
    for title, body in sections:
        draw_text(pdf, x, y, title, 10, "Report-Bold")
        y = draw_paragraph(pdf, x, y - 12, body, width, size=9, leading=11)
        y -= 8
    if y < 43:
        raise ValueError("Integration notes extend into the footer.")


def build_pdf():
    figures = INDEPENDENT_FIGURES + INTEGRATED_FIGURES
    missing = [name for name, _, _, _ in figures if not (SCREENSHOT_DIR / name).is_file()]
    if missing:
        raise FileNotFoundError("Waiting for screenshots: " + ", ".join(missing))
    register_fonts()
    page_width, page_height = landscape(A4)
    left = 36
    right = page_width - left

    pdf = canvas.Canvas(str(PDF_PATH), pagesize=(page_width, page_height), pageCompression=1)
    pdf.setTitle("Forest in Motion - Intermediate Rendering Progress")
    pdf.setSubject("USC CSCI 580 intermediate graphics progress, November 21, 2026")
    pdf.setAuthor("Forest in Motion project team")
    pdf.setCreator("ReportLab")

    draw_header(pdf, left, right, "Intermediate Rendering Progress / Independent test scenes")
    gap = 18
    image_width = (right - left - gap * 2) / 3
    image_height = image_width * 9 / 16
    for i, figure in enumerate(INDEPENDENT_FIGURES):
        x = left + (i % 3) * (image_width + gap)
        top = 510 if i < 3 else 292
        draw_figure(pdf, x, top, image_width, image_height, figure)
    draw_footer(pdf, left, right, 1, "Independent scenes used to develop and check the graphics modules before integration.")
    pdf.showPage()

    image_width = 352
    image_height = 198
    gap = 24
    left = (page_width - image_width * 2 - gap) / 2
    right = page_width - left
    draw_header(pdf, left, right, "Intermediate Rendering Progress / Integrated forest")
    placements = ((left, 516), (left + image_width + gap, 516), (left, 278))
    for (x, top), figure in zip(placements, INTEGRATED_FIGURES):
        draw_figure(pdf, x, top, image_width, image_height, figure)
    draw_integration_notes(pdf, left + image_width + gap, 278, image_width)
    draw_footer(pdf, left, right, 2, "ForestDemo combines the terrain, lighting, wind and camera prototypes.")
    pdf.showPage()
    pdf.save()

    reader = PdfReader(PDF_PATH)
    if len(reader.pages) != 2:
        raise AssertionError("The progress report must contain exactly two pages.")
    text = "\n".join(page.extract_text() for page in reader.pages)
    required_text = [figure[2] for figure in INDEPENDENT_FIGURES]
    required_text.extend(("Forest in Motion", "USC CSCI 580", "81 trees", "Speed-dependent datamoshing"))
    for required in required_text:
        if required not in text:
            raise AssertionError(f"Missing PDF text: {required}")
    print(f"Created {PDF_PATH}")


def render_preview():
    executable = shutil.which("pdftoppm")
    if executable is None:
        raise FileNotFoundError("Poppler pdftoppm is required for visual validation.")
    for page_number, preview in enumerate((PREVIEW_PATH, SECOND_PREVIEW_PATH), start=1):
        subprocess.run(
            [executable, "-png", "-singlefile", "-f", str(page_number), "-l", str(page_number),
             "-r", "180", str(PDF_PATH), str(preview.with_suffix(""))],
            check=True,
        )
        print(f"Rendered {preview}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Build the two-page graphics progress report.")
    parser.add_argument("--skip-preview", action="store_true")
    args = parser.parse_args()
    build_pdf()
    if not args.skip_preview:
        render_preview()
