using static Papery.TestFiles.Layout;

namespace Papery.TestFiles.Generators;

/// <summary>
/// Realistic everyday documents for the Store screenshots: an invoice, a service agreement waiting for a
/// signature, and a short quarterly report with a chart. People judge a PDF app by whether it looks like
/// their own paperwork, not by test patterns. Every name and number here is made up.
/// </summary>
internal static class StoreDocs
{
    private static readonly XFont Display = new("Arial", 26, XFontStyleEx.Bold);
    private static readonly XFont H2 = new("Arial", 13, XFontStyleEx.Bold);
    private static readonly XFont Body = new("Arial", 10.5);
    private static readonly XFont BodyBold = new("Arial", 10.5, XFontStyleEx.Bold);
    private static readonly XFont Small = new("Arial", 8.5);
    private static readonly XBrush Navy = new XSolidBrush(XColor.FromArgb(15, 32, 56));
    private static readonly XBrush Grey = new XSolidBrush(XColor.FromArgb(100, 112, 128));
    private static readonly XBrush Teal = new XSolidBrush(XColor.FromArgb(13, 148, 136));
    private static readonly XBrush TealSoft = new XSolidBrush(XColor.FromArgb(204, 239, 235));
    private static readonly XBrush Band = new XSolidBrush(XColor.FromArgb(244, 246, 248));
    private static readonly XPen Hair = new(XColor.FromArgb(222, 226, 232), 0.8);

    public static void All(string folder)
    {
        Directory.CreateDirectory(folder);
        Invoice(Path.Combine(folder, "Invoice INV-2041 Harbor & Pine.pdf"));
        Agreement(Path.Combine(folder, "Service agreement - Maple Street Bakery.pdf"));
        Report(Path.Combine(folder, "Q3 2026 report.pdf"));
    }

    private static double Right(PdfPage page) => page.Width.Point - Margin;

    public static void Invoice(string path)
    {
        var doc = new SharpDoc();
        doc.Info.Title = "Invoice INV-2041";
        var page = AddPage(doc, A4);
        using var g = XGraphics.FromPdfPage(page);
        double right = Right(page);

        g.DrawRectangle(Teal, Margin, Margin, 30, 30);
        g.DrawString("Harbor & Pine", H2, Navy, Margin + 42, Margin + 2, XStringFormats.TopLeft);
        g.DrawString("Design Co.", Small, Grey, Margin + 42, Margin + 19, XStringFormats.TopLeft);
        g.DrawString("INVOICE", Display, Navy, right, Margin - 4, XStringFormats.TopRight);
        g.DrawString("INV-2041", Body, Grey, right, Margin + 30, XStringFormats.TopRight);

        double y = Margin + 90;
        g.DrawString("Billed to", Small, Grey, Margin, y, XStringFormats.TopLeft);
        g.DrawString("Issued", Small, Grey, Margin + 250, y, XStringFormats.TopLeft);
        g.DrawString("Due", Small, Grey, Margin + 370, y, XStringFormats.TopLeft);
        y += 14;
        string[] billed = ["Maple Street Bakery", "18 Maple Street", "Riverton, RT4 2AB"];
        for (int i = 0; i < billed.Length; i++)
        {
            g.DrawString(billed[i], i == 0 ? BodyBold : Body, Navy, Margin, y + (i * 15), XStringFormats.TopLeft);
        }

        g.DrawString("3 Nov 2026", Body, Navy, Margin + 250, y, XStringFormats.TopLeft);
        g.DrawString("3 Dec 2026", Body, Navy, Margin + 370, y, XStringFormats.TopLeft);

        y += 75;
        (string Item, string Qty, string Rate, string Amount)[] rows =
        [
            ("Brand refresh: logo and colour system", "1", "1,800.00", "1,800.00"),
            ("Menu design, two sides, print ready", "1", "450.00", "450.00"),
            ("Shop window graphics", "3", "120.00", "360.00"),
            ("Photography, half day on site", "1", "380.00", "380.00"),
            ("Website home page update", "6 h", "65.00", "390.00"),
        ];
        double[] cols = [Margin, Margin + 290, Margin + 350, right];
        g.DrawRectangle(Band, Margin, y, right - Margin, 24);
        g.DrawString("Description", Small, Grey, cols[0] + 8, y + 7, XStringFormats.TopLeft);
        g.DrawString("Qty", Small, Grey, cols[1], y + 7, XStringFormats.TopLeft);
        g.DrawString("Rate", Small, Grey, cols[2], y + 7, XStringFormats.TopLeft);
        g.DrawString("Amount", Small, Grey, cols[3] - 8, y + 7, XStringFormats.TopRight);
        y += 24;
        foreach (var r in rows)
        {
            g.DrawString(r.Item, Body, Navy, cols[0] + 8, y + 9, XStringFormats.TopLeft);
            g.DrawString(r.Qty, Body, Navy, cols[1], y + 9, XStringFormats.TopLeft);
            g.DrawString(r.Rate, Body, Navy, cols[2], y + 9, XStringFormats.TopLeft);
            g.DrawString(r.Amount, Body, Navy, cols[3] - 8, y + 9, XStringFormats.TopRight);
            y += 32;
            g.DrawLine(Hair, Margin, y, right, y);
        }

        y += 18;
        foreach (var (label, value, strong) in new[] { ("Subtotal", "3,380.00", false), ("VAT 20%", "676.00", false), ("Total due (GBP)", "4,056.00", true) })
        {
            g.DrawString(label, strong ? BodyBold : Body, strong ? Navy : Grey, right - 170, y, XStringFormats.TopLeft);
            g.DrawString(value, strong ? H2 : Body, Navy, right - 8, y - (strong ? 2 : 0), XStringFormats.TopRight);
            y += strong ? 0 : 20;
        }

        y += 60;
        g.DrawRectangle(TealSoft, Margin, y, right - Margin, 70);
        g.DrawString("Payment", BodyBold, Navy, Margin + 14, y + 12, XStringFormats.TopLeft);
        g.DrawString("Bank transfer to Harbor & Pine Design Co., quoting INV-2041.", Body, Navy, Margin + 14, y + 30, XStringFormats.TopLeft);
        g.DrawString("Thank you for your business.", Body, Grey, Margin + 14, y + 46, XStringFormats.TopLeft);

        g.DrawString("Harbor & Pine Design Co. · 4 Quay Lane, Riverton · hello@harborandpine.example", Small, Grey, page.Width.Point / 2, page.Height.Point - 40, XStringFormats.TopCenter);
        doc.Save(path);
    }

    public static void Agreement(string path)
    {
        var doc = new SharpDoc();
        doc.Info.Title = "Service agreement";
        string[] clauses =
        [
            "1. Services. Harbor & Pine Design Co. (\"the Studio\") will design a new brand identity, menu and shop window graphics for Maple Street Bakery (\"the Client\") as described in the attached proposal dated 20 October 2026.",
            "2. Timeline. Work starts on 10 November 2026. The Studio will share first designs within ten working days and final files by 15 December 2026, provided the Client gives feedback within five working days of each round.",
            "3. Fees. The total fee is £3,380 plus VAT. Half is invoiced when this agreement is signed and half on delivery of final files. Invoices are due within 30 days.",
            "4. Changes. Two rounds of changes are included. Further changes are charged at £65 per hour, agreed in writing before work begins.",
            "5. Ownership. When the final invoice is paid, the Client owns the final designs. The Studio may show the work in its portfolio unless the Client asks it not to.",
            "6. Confidentiality. Both parties keep the other's business information private and use it only for this project.",
            "7. Ending the agreement. Either party may end this agreement with 14 days' written notice. The Client pays for work done up to that date.",
        ];

        var page = AddPage(doc, A4);
        var g = XGraphics.FromPdfPage(page);
        double right = Right(page), width = right - Margin;
        g.DrawString("Service agreement", Display, Navy, Margin, Margin, XStringFormats.TopLeft);
        g.DrawString("Between Harbor & Pine Design Co. and Maple Street Bakery · 6 November 2026", Body, Grey, Margin, Margin + 38, XStringFormats.TopLeft);
        g.DrawRectangle(Teal, Margin, Margin + 62, 48, 3);

        double y = Margin + 90;
        foreach (string clause in clauses)
        {
            y = DrawWrapped(g, clause, Body, Navy, Margin, y, width) + 10;
        }

        y += 24;
        foreach (var (who, x) in new[] { ("For Harbor & Pine Design Co.", Margin), ("For Maple Street Bakery", Margin + (width / 2) + 10) })
        {
            double w = (width / 2) - 10;
            g.DrawString(who, Small, Grey, x, y, XStringFormats.TopLeft);
            g.DrawLine(new XPen(XColor.FromArgb(150, 160, 175), 0.9), x, y + 60, x + w, y + 60);
            g.DrawString("Signature", Small, Grey, x, y + 64, XStringFormats.TopLeft);
            g.DrawLine(Hair, x, y + 100, x + w, y + 100);
            g.DrawString("Name and date", Small, Grey, x, y + 104, XStringFormats.TopLeft);
        }

        g.DrawString("Page 1 of 1", Small, Grey, page.Width.Point / 2, page.Height.Point - 40, XStringFormats.TopCenter);
        g.Dispose();
        doc.Save(path);
    }

    public static void Report(string path)
    {
        var doc = new SharpDoc();
        doc.Info.Title = "Q3 2026 report";

        // Cover
        var page = AddPage(doc, A4);
        using (var g = XGraphics.FromPdfPage(page))
        {
            g.DrawRectangle(Navy, 0, 0, page.Width.Point, page.Height.Point * 0.55);
            g.DrawString("QUARTERLY REPORT", Small, new XSolidBrush(XColor.FromArgb(150, 220, 212)), Margin, 180, XStringFormats.TopLeft);
            g.DrawString("Q3 2026", new XFont("Arial", 54, XFontStyleEx.Bold), XBrushes.White, Margin, 200, XStringFormats.TopLeft);
            g.DrawString("Maple Street Bakery", new XFont("Arial", 18), XBrushes.White, Margin, 280, XStringFormats.TopLeft);
            double y = (page.Height.Point * 0.55) + 50;
            foreach (var (n, label) in new[] { ("£142k", "Revenue, up 18% on Q2"), ("2,310", "Orders through the website"), ("4.8", "Average review score") })
            {
                g.DrawString(n, new XFont("Arial", 28, XFontStyleEx.Bold), Navy, Margin, y, XStringFormats.TopLeft);
                g.DrawString(label, Body, Grey, Margin + 130, y + 12, XStringFormats.TopLeft);
                y += 62;
            }
        }

        // Results with a chart
        page = AddPage(doc, A4);
        using (var g = XGraphics.FromPdfPage(page))
        {
            double right = Right(page), width = right - Margin;
            g.DrawString("Results", Display, Navy, Margin, Margin, XStringFormats.TopLeft);
            double y = DrawWrapped(g, "Revenue grew in every month of the quarter, led by the new website ordering and the weekend market stall. Wholesale to two local cafés started in August and now makes up 12% of sales.", Body, Navy, Margin, Margin + 50, width) + 20;

            g.DrawString("Revenue by month (£ thousands)", H2, Navy, Margin, y, XStringFormats.TopLeft);
            y += 30;
            (string Month, double Value)[] months = [("Apr", 36), ("May", 38), ("Jun", 40.5), ("Jul", 44), ("Aug", 47.5), ("Sep", 50.5)];
            double chartH = 200, barW = width / months.Length * 0.55, slot = width / months.Length;
            for (int i = 0; i <= 4; i++)
            {
                double gy = y + chartH - (i * chartH / 4);
                g.DrawLine(Hair, Margin, gy, right, gy);
                g.DrawString((i * 15).ToString(CultureInfo.InvariantCulture), Small, Grey, Margin - 6, gy - 5, XStringFormats.TopRight);
            }

            for (int i = 0; i < months.Length; i++)
            {
                double h = months[i].Value / 60 * chartH;
                double x = Margin + (i * slot) + ((slot - barW) / 2);
                g.DrawRectangle(i >= 3 ? Teal : TealSoft, x, y + chartH - h, barW, h);
                g.DrawString(months[i].Month, Small, Grey, x + (barW / 2), y + chartH + 6, XStringFormats.TopCenter);
            }

            y += chartH + 50;
            g.DrawString("What changed", H2, Navy, Margin, y, XStringFormats.TopLeft);
            y += 24;
            foreach (string point in new[]
            {
                "Online ordering launched on 1 July; 41% of orders now come through the website.",
                "Opening hours extended to 7 pm on Fridays, adding about £1,900 a month.",
                "Ingredient costs rose 6%; prices on six products went up by 20p in September.",
            })
            {
                g.DrawEllipse(Teal, Margin, y + 5, 5, 5);
                y = DrawWrapped(g, point, Body, Navy, Margin + 14, y, width - 14) + 6;
            }
        }

        // Plans
        page = AddPage(doc, A4);
        using (var g = XGraphics.FromPdfPage(page))
        {
            double width = Right(page) - Margin;
            g.DrawString("Plans for Q4", Display, Navy, Margin, Margin, XStringFormats.TopLeft);
            double y = Margin + 56;
            foreach (var (head, text) in new[]
            {
                ("Christmas orders", "Pre-orders open on 1 November with collection slots, so the shop isn't overwhelmed in the last week."),
                ("A second oven", "Quotes are in; the preferred one costs £6,400 and would lift weekend capacity by about a third."),
                ("Hiring", "One full-time baker from December and two seasonal shop assistants from mid-November."),
                ("New brand", "Harbor & Pine deliver the refreshed logo, menu and window graphics in December."),
            })
            {
                g.DrawString(head, H2, Navy, Margin, y, XStringFormats.TopLeft);
                y = DrawWrapped(g, text, Body, Navy, Margin, y + 20, width) + 18;
            }
        }

        // A few more pages, so Organise shows a real board rather than three lonely thumbnails.
        (string Title, string Text)[] more =
        [
            ("Sales by product", "Bread and morning goods remain the core of the business at 46% of sales. Cakes to order grew fastest, up 31%, helped by the website's new order form. Coffee is steady at 14%."),
            ("Website", "Since online ordering launched, the site has taken 2,310 orders. Most arrive between 7 and 9 pm for collection the next morning. Average basket: £17.40."),
            ("Customers", "Reviews average 4.8 from 212 ratings. The most common praise is for the sourdough and the staff; the most common complaint is the Saturday queue."),
            ("Costs", "Flour and butter prices rose 6% in the quarter. Energy costs fell slightly after the move to a fixed tariff in July. Wages are 38% of revenue."),
            ("Team", "Eleven people work at the bakery: six bakers, four in the shop and one on deliveries and wholesale. Two new starters joined in September."),
        ];
        foreach (var (title, text) in more)
        {
            page = AddPage(doc, A4);
            using var g = XGraphics.FromPdfPage(page);
            double width = Right(page) - Margin;
            g.DrawString(title, Display, Navy, Margin, Margin, XStringFormats.TopLeft);
            double y = DrawWrapped(g, text, Body, Navy, Margin, Margin + 56, width) + 20;
            for (int row = 0; row < 6; row++)
            {
                g.DrawRectangle(row % 2 == 0 ? Band : XBrushes.White, Margin, y, width, 26);
                g.DrawRectangle(TealSoft, Margin + 8, y + 9, 40 + (row * 37 % 140), 8);
                y += 26;
            }
        }

        doc.Save(path);
    }
}
