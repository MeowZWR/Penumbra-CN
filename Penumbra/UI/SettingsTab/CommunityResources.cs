using Dalamud.Interface;
using Dalamud.Interface.ImGuiNotification;
using ImSharp;
using Luna;
using Utf8LabelHandler = ImSharp.Utf8StringHandler<ImSharp.LabelStringHandlerBuffer>;
using Utf8TextHandler = ImSharp.Utf8StringHandler<ImSharp.TextStringHandlerBuffer>;

namespace Penumbra.UI;

/// <summary> Unified collapsible section displaying community links and common mod resources. </summary>
public static class CommunityResources
{
    private const long CopyFeedbackDurationMs = 1500;

    private const string ChineseModDiscordAddress       = "https://discord.gg/QvrVye3";
    private const string NewbieQqGroupNumber            = "1124679403";
    private const string NewbieQqGroupAddress           = "https://qm.qq.com/q/Y2pGwyrAmm";
    private const string LightlessCnDiscordAddress      = "https://discord.gg/usCnZFhEHs";
    private const string OtterPlaceDiscordAddress       = "https://discord.gg/JhWKPMXbV";
    private const string XivModArchiveAddress           = "https://www.xivmodarchive.com/";
    private const string HeliosphereAddress             = "https://heliosphere.app/";
    private const string InternationalDiscordAddress    = "https://discord.gg/kVva7DHV4r";

    private static readonly AwesomeIcon ExternalLinkIcon = FontAwesomeIcon.ExternalLinkAlt;
    private static readonly AwesomeIcon WarningTriIcon   = FontAwesomeIcon.ExclamationTriangle;

    private static readonly long[] CopiedUntilTicks = new long[5];

    private enum TagKind : byte
    {
        FeaturedCommunity,
        ModCommunity,
        RelatedCommunity,
        ModResources,
        UpstreamCommunity,
    }

    private readonly record struct CommunityCard(
        int CopySlot,
        TagKind Kind,
        StringU8 Tag,
        StringU8 Title,
        StringU8 Platform,
        StringU8 Description,
        string? Url,
        StringU8 OpenLabel,
        string CopyValue,
        StringU8 CopyLabel,
        StringU8 CopyTooltip,
        bool IsFeatured = false);

    private static readonly CommunityCard[] Cards =
    [
        new(
            0,
            TagKind.ModCommunity,
            new StringU8("模组社群"u8),
            new StringU8("FFXIV MOD CN"u8),
            new StringU8("Discord"u8),
            new StringU8("专注纹理与模型修改的国服模组交流平台"u8),
            ChineseModDiscordAddress,
            new StringU8("打开"u8),
            ChineseModDiscordAddress,
            new StringU8("复制"u8),
            new StringU8($"复制邀请链接：{ChineseModDiscordAddress}")),
        new(
            1,
            TagKind.FeaturedCommunity,
            new StringU8("推荐社群"u8),
            new StringU8("宝宝巴士新人模组交流"u8),
            new StringU8("QQ 群"u8),
            new StringU8("新人答疑与友好交流，分享心得与自制模组"u8),
            NewbieQqGroupAddress,
            new StringU8("加入"u8),
            NewbieQqGroupNumber,
            new StringU8("复制群号"u8),
            new StringU8($"点击复制 QQ 群号：{NewbieQqGroupNumber}"),
            IsFeatured: true),
        new(
            2,
            TagKind.RelatedCommunity,
            new StringU8("关联社群"u8),
            new StringU8("Lightless CN"u8),
            new StringU8("Discord"u8),
            new StringU8("让他人看见你眼中的自己 · 外观联机同步插件"u8),
            LightlessCnDiscordAddress,
            new StringU8("打开"u8),
            LightlessCnDiscordAddress,
            new StringU8("复制"u8),
            new StringU8($"复制邀请链接：{LightlessCnDiscordAddress}")),
        new(
            3,
            TagKind.RelatedCommunity,
            new StringU8("关联社群"u8),
            new StringU8("Otter Place 獭窝"u8),
            new StringU8("Discord"u8),
            new StringU8("基于 goatcorp 分支提供国服卫月适配"u8),
            OtterPlaceDiscordAddress,
            new StringU8("打开"u8),
            OtterPlaceDiscordAddress,
            new StringU8("复制"u8),
            new StringU8($"复制邀请链接：{OtterPlaceDiscordAddress}")),
    ];

    /// <summary> Draw the unified collapsible community &amp; resources section. </summary>
    public static void Draw(MessageService message)
    {
        var scale = Im.Style.GlobalScale;

        using var header = Im.Tree.HeaderId("社区与常用资源"u8);
        DrawHeaderOverlay(header, scale);
        if (!header)
            return;

        var availWidth = Im.ContentRegion.Available.X;
        var cardGap    = new Vector2(8f, 8f) * scale;

        Im.Dummy(new Vector2(0, 2f * scale));

        DrawCardGrid(message, availWidth, cardGap, scale);
        DrawModSitesBar(message, availWidth, cardGap.Y, scale);
        DrawUpstreamBar(message, availWidth, scale);

        Im.Dummy(new Vector2(0, 4f * scale));
    }

    private static void DrawHeaderOverlay(bool isOpen, float scale)
    {
        var headerMin = Im.Item.UpperLeftCorner;
        var headerMax = Im.Item.LowerRightCorner;
        var drawList  = Im.Window.DrawList;

        var accent   = GetThemeAccent();
        var barRect  = Rectangle.FromSize(headerMin, new Vector2(3f * scale, headerMax.Y - headerMin.Y));
        var barColor = accent.WithAlpha(isOpen ? 0.90f : 0.75f);
        drawList.Shape.RectangleFilled(barRect, barColor, Im.Style.FrameRounding, ImDrawFlagsRectangle.RoundCornersLeft);

        var hint       = isOpen ? "点击收起"u8 : "交流群·常用模组站点"u8;
        var hintSize   = Im.Font.CalculateSize(hint);
        var titleWidth = Im.Font.CalculateSize("社区与常用资源"u8).X + Im.Style.FrameHeight + Im.Style.ItemSpacing.X * 2;
        if (headerMax.X - headerMin.X <= titleWidth + hintSize.X + Im.Style.FramePadding.X * 2)
            return;

        var hintColor = isOpen
            ? Im.Color.Get(ImGuiColor.TextDisabled)
            : BlendRgb(Im.Color.Get(ImGuiColor.TextDisabled), Im.Color.Get(ImGuiColor.Text), 0.38f);
        var hintPos = new Vector2(
            headerMax.X - hintSize.X - Im.Style.FramePadding.X * 1.5f,
            headerMin.Y + (headerMax.Y - headerMin.Y - hintSize.Y) * 0.5f);
        drawList.Text(hintPos, hintColor, hint);
    }

    private static void DrawCardGrid(MessageService message, float availWidth, Vector2 cardGap, float scale)
    {
        var twoColumns = availWidth >= 520f * scale;
        var cardWidth  = twoColumns ? MathF.Floor((availWidth - cardGap.X) * 0.5f) : availWidth;
        var cardPad    = new Vector2(10f, 8f) * scale;

        if (!twoColumns)
        {
            for (var i = 0; i < Cards.Length; ++i)
            {
                var start  = Im.Cursor.ScreenPosition;
                var layout = MeasureCard(in Cards[i], cardWidth, cardPad, scale, forceStacked: false);
                DrawSingleCard(message, in Cards[i], start, cardWidth, layout.Height, layout.Stacked, cardPad, scale);
                AdvanceCursor(start, layout.Height + cardGap.Y);
            }

            return;
        }

        for (var row = 0; row < Cards.Length; row += 2)
        {
            var start     = Im.Cursor.ScreenPosition;
            var leftCard  = Cards[row];
            var rightCard = Cards[row + 1];

            var leftMeasure  = MeasureCard(in leftCard, cardWidth, cardPad, scale, forceStacked: false);
            var rightMeasure = MeasureCard(in rightCard, cardWidth, cardPad, scale, forceStacked: false);
            var rowStacked   = leftMeasure.Stacked || rightMeasure.Stacked;
            if (rowStacked)
            {
                if (!leftMeasure.Stacked)
                    leftMeasure = MeasureCard(in leftCard, cardWidth, cardPad, scale, forceStacked: true);
                if (!rightMeasure.Stacked)
                    rightMeasure = MeasureCard(in rightCard, cardWidth, cardPad, scale, forceStacked: true);
            }

            var rowHeight = MathF.Max(leftMeasure.Height, rightMeasure.Height);
            DrawSingleCard(message, in leftCard, start, cardWidth, rowHeight, rowStacked, cardPad, scale);

            var rightStart = new Vector2(start.X + cardWidth + cardGap.X, start.Y);
            var rightWidth = MathF.Max(0f, availWidth - cardWidth - cardGap.X);
            DrawSingleCard(message, in rightCard, rightStart, rightWidth, rowHeight, rowStacked, cardPad, scale);

            AdvanceCursor(start, rowHeight + cardGap.Y);
        }
    }

    private readonly record struct CardMeasure(float Height, bool Stacked);

    private static CardMeasure MeasureCard(in CommunityCard card, float cardWidth, Vector2 cardPad, float scale, bool forceStacked)
    {
        var extraLeftPad = card.IsFeatured ? 3f * scale : 0f;
        var innerWidth   = MathF.Max(1f, cardWidth - cardPad.X * 2 - extraLeftPad);
        var innerGap     = Im.Style.ItemInnerSpacing.X;
        var lineGap      = MathF.Max(4f * scale, Im.Style.ItemInnerSpacing.Y);
        var pillSize     = CalculatePillSize(card.Tag.Span, scale);
        var titleWidth   = Im.Font.CalculateSize(card.Title.Span).X;
        var buttonsWidth = CalculateCardButtonsWidth(in card);
        var leftAvail    = innerWidth - buttonsWidth - 10f * scale;

        var headerLineHeight = MathF.Max(pillSize.Y, Im.Style.TextHeight);
        var stacked          = forceStacked || leftAvail < MathF.Max(175f * scale, pillSize.X + MathF.Min(titleWidth, 120f * scale) + innerGap);

        if (!stacked)
        {
            var descSize = Im.Font.CalculateSize(card.Description.Span, false, leftAvail);
            var descH    = descSize.Y <= Im.Style.TextHeight * 2.15f ? descSize.Y : Im.Style.TextHeight;
            var leftH    = headerLineHeight + lineGap + descH;
            var contentH = MathF.Max(leftH, Im.Style.FrameHeight);
            return new CardMeasure(cardPad.Y * 2 + contentH, false);
        }

        var stackedDescH = Im.Font.CalculateSize(card.Description.Span, false, innerWidth).Y;
        var totalH       = cardPad.Y * 2 + headerLineHeight + lineGap + stackedDescH + lineGap + Im.Style.FrameHeight;
        return new CardMeasure(totalH, true);
    }

    private static void DrawSingleCard(MessageService message, in CommunityCard card, Vector2 pos, float width, float height,
        bool stacked, Vector2 cardPad, float scale)
    {
        using var idScope = Im.Id.Push(card.CopySlot);

        var rect        = Rectangle.FromSize(pos, new Vector2(width, height));
        var rounding    = MathF.Max(Im.Style.FrameRounding, 4f * scale);
        var bgColor     = Im.Color.Get(ImGuiColor.FrameBackground, 0.34f);
        var borderColor = Im.Color.Get(ImGuiColor.Border, 0.65f);
        DrawCardSurface(rect, bgColor, borderColor, rounding, scale);

        if (card.IsFeatured)
        {
            var barRect = Rectangle.FromSize(pos, new Vector2(3.5f * scale, height));
            Im.Window.DrawList.Shape.RectangleFilled(barRect, GetThemeAccent(), rounding, ImDrawFlagsRectangle.RoundCornersLeft);
        }

        var extraLeftPad = card.IsFeatured ? 3f * scale : 0f;
        var innerWidth   = MathF.Max(1f, width - cardPad.X * 2 - extraLeftPad);
        var innerGap     = Im.Style.ItemInnerSpacing.X;
        var lineGap      = MathF.Max(4f * scale, Im.Style.ItemInnerSpacing.Y);
        var pillSize     = CalculatePillSize(card.Tag.Span, scale);
        var buttonsWidth = CalculateCardButtonsWidth(in card);
        var textAreaW    = stacked ? innerWidth : MathF.Max(1f, innerWidth - buttonsWidth - 10f * scale);
        var headerLineH  = MathF.Max(pillSize.Y, Im.Style.TextHeight);

        var contentPos = new Vector2(pos.X + cardPad.X + extraLeftPad, pos.Y + cardPad.Y);
        if (!stacked)
        {
            var descSize  = Im.Font.CalculateSize(card.Description.Span, false, textAreaW);
            var descH     = descSize.Y <= Im.Style.TextHeight * 2.15f ? descSize.Y : Im.Style.TextHeight;
            var leftBlock = headerLineH + lineGap + descH;
            contentPos.Y = pos.Y + MathF.Max(cardPad.Y, (height - leftBlock) * 0.5f);
        }

        // Row 1: [Category Pill] Title Platform
        DrawCardHeaderLine(in card, contentPos, textAreaW, headerLineH, scale);

        // Row 2: Description
        var descPos = new Vector2(contentPos.X, contentPos.Y + headerLineH + lineGap);
        DrawDescriptionText(card.Description.Span, descPos, textAreaW, !stacked);

        // Buttons
        var buttonsX = pos.X + width - cardPad.X - buttonsWidth;
        var buttonsY = stacked
            ? pos.Y + height - cardPad.Y - Im.Style.FrameHeight
            : pos.Y + (height - Im.Style.FrameHeight) * 0.5f;
        DrawCardActionButtons(message, in card, new Vector2(buttonsX, buttonsY), innerGap);
    }

    private static void DrawCardHeaderLine(in CommunityCard card, Vector2 pos, float maxWidth, float lineHeight, float scale)
    {
        var innerGap = Im.Style.ItemInnerSpacing.X;
        var cursorX  = pos.X;
        var maxX     = pos.X + maxWidth;

        var pillSize = CalculatePillSize(card.Tag.Span, scale);
        var pillY    = pos.Y + (lineHeight - pillSize.Y) * 0.5f;
        DrawTagPill(card.Tag.Span, card.Kind, new Vector2(cursorX, pillY), pillSize, scale);
        cursorX += pillSize.X + innerGap;

        var textY        = pos.Y + (lineHeight - Im.Style.TextHeight) * 0.5f;
        var platformSize = Im.Font.CalculateSize(card.Platform.Span);
        var titleSize    = Im.Font.CalculateSize(card.Title.Span);
        var remainWidth  = MathF.Max(0f, maxX - cursorX);
        var textColor    = Im.Color.Get(ImGuiColor.Text);
        var mutedColor   = Im.Color.Get(ImGuiColor.TextDisabled);

        if (titleSize.X + innerGap + platformSize.X <= remainWidth)
        {
            Im.Window.DrawList.Text(new Vector2(cursorX, textY), textColor, card.Title.Span);
            cursorX += titleSize.X + innerGap;
            Im.Window.DrawList.Text(new Vector2(cursorX, textY), mutedColor, card.Platform.Span);
        }
        else if (remainWidth > 0)
        {
            var showPlatform = remainWidth - platformSize.X - innerGap >= 80f * scale;
            var titleMaxW    = showPlatform ? remainWidth - platformSize.X - innerGap : remainWidth;
            DrawTruncatedText(card.Title.Span, new Vector2(cursorX, textY), titleMaxW, textColor,
                $"{card.Title} ({card.Platform})");
            if (showPlatform)
            {
                var usedW = MathF.Min(titleSize.X, titleMaxW);
                Im.Window.DrawList.Text(new Vector2(cursorX + usedW + innerGap, textY), mutedColor, card.Platform.Span);
            }
        }
    }

    private static void DrawCardActionButtons(MessageService message, in CommunityCard card, Vector2 pos, float innerGap)
    {
        var cursorX = pos.X;

        if (card.Url is not null)
        {
            var openW     = CalculateOpenButtonWidth(card.OpenLabel.Span);
            var openLabel = card.OpenLabel.Span.SequenceEqual("加入"u8) ? "加入##open"u8 : "打开##open"u8;
            Im.Cursor.ScreenPosition = new Vector2(cursorX, pos.Y);
            if (ImEx.Icon.LabeledButton(ExternalLinkIcon, openLabel, $"在浏览器中打开 {card.Title}\n{card.Url}",
                    new Vector2(openW, Im.Style.FrameHeight), iconFlags: ImEx.Icon.IconFlags.AfterLabel))
                OpenUrl(message, card.Url, card.Title.ToString());

            cursorX += openW + innerGap;
        }

        var copyW = CalculateCopyButtonWidth(card.CopyLabel.Span);
        Im.Cursor.ScreenPosition = new Vector2(cursorX, pos.Y);
        DrawCopyButton(card.CopySlot, card.CopyLabel, card.CopyValue, card.CopyTooltip, copyW);
    }

    private static void DrawModSitesBar(MessageService message, float availWidth, float gapAfter, float scale)
    {
        using var idScope = Im.Id.Push("ModSitesBar"u8);

        var tag      = "模组资源"u8;
        var title    = "常用模组站"u8;
        var desc     = "外观、动作、坐骑等多类型模组检索下载"u8;
        var xmaLabel = "XivModArchive"u8;
        var hsLabel  = "Heliosphere"u8;

        var start      = Im.Cursor.ScreenPosition;
        var cardPad    = new Vector2(10f, 8f) * scale;
        var innerGap   = Im.Style.ItemInnerSpacing.X;
        var lineGap    = MathF.Max(4f * scale, Im.Style.ItemInnerSpacing.Y);
        var innerWidth = MathF.Max(1f, availWidth - cardPad.X * 2);

        var pillSize  = CalculatePillSize(tag, scale);
        var titleSize = Im.Font.CalculateSize(title);
        var descSize  = Im.Font.CalculateSize(desc);
        var xmaW      = ImEx.Icon.CalculateLabeledButtonSize(ExternalLinkIcon, xmaLabel).X;
        var hsW       = ImEx.Icon.CalculateLabeledButtonSize(ExternalLinkIcon, hsLabel).X;
        var buttonsW  = xmaW + innerGap + hsW;
        var headerH   = MathF.Max(pillSize.Y, Im.Style.TextHeight);

        var singleLineLeftW = pillSize.X + innerGap + titleSize.X + innerGap * 1.5f + descSize.X;
        var titleOnlyLeftW  = pillSize.X + innerGap + titleSize.X;

        var singleRow = singleLineLeftW + 12f * scale + buttonsW <= innerWidth;
        var twoRow    = !singleRow && titleOnlyLeftW + 12f * scale + buttonsW <= innerWidth;

        float barHeight;
        if (singleRow)
        {
            barHeight = cardPad.Y * 2 + MathF.Max(Im.Style.FrameHeight, headerH);
        }
        else if (twoRow)
        {
            var wrappedDescH = Im.Font.CalculateSize(desc, false, innerWidth).Y;
            barHeight = cardPad.Y * 2 + MathF.Max(Im.Style.FrameHeight, headerH) + lineGap + wrappedDescH;
        }
        else
        {
            var wrappedDescH  = Im.Font.CalculateSize(desc, false, innerWidth).Y;
            var btnRows       = buttonsW <= innerWidth ? 1 : 2;
            var btnBlockH     = btnRows * Im.Style.FrameHeight + (btnRows - 1) * lineGap;
            barHeight = cardPad.Y * 2 + headerH + lineGap + wrappedDescH + lineGap + btnBlockH;
        }

        var rect        = Rectangle.FromSize(start, new Vector2(availWidth, barHeight));
        var rounding    = MathF.Max(Im.Style.FrameRounding, 4f * scale);
        var bgColor     = Im.Color.Get(ImGuiColor.FrameBackground, 0.24f);
        var borderColor = Im.Color.Get(ImGuiColor.Border, 0.50f);
        DrawCardSurface(rect, bgColor, borderColor, rounding, scale);

        var titleColor = BlendRgb(Im.Color.Get(ImGuiColor.Text), Im.Color.Get(ImGuiColor.TextDisabled), 0.22f);
        var contentX   = start.X + cardPad.X;
        if (singleRow)
        {
            var rowCenterY = start.Y + barHeight * 0.5f;
            var curX       = contentX;
            DrawTagPill(tag, TagKind.ModResources, new Vector2(curX, rowCenterY - pillSize.Y * 0.5f), pillSize, scale);
            curX += pillSize.X + innerGap;

            Im.Window.DrawList.Text(new Vector2(curX, rowCenterY - Im.Style.TextHeight * 0.5f), titleColor, title);
            curX += titleSize.X + innerGap * 1.5f;

            Im.Window.DrawList.Text(new Vector2(curX, rowCenterY - Im.Style.TextHeight * 0.5f), Im.Color.Get(ImGuiColor.TextDisabled), desc);

            var btnY = rowCenterY - Im.Style.FrameHeight * 0.5f;
            DrawModSiteButtons(message, new Vector2(start.X + availWidth - cardPad.X - buttonsW, btnY), xmaW, hsW, innerGap, wrap: false, 0f);
        }
        else if (twoRow)
        {
            var topRowH    = MathF.Max(Im.Style.FrameHeight, headerH);
            var topCenterY = start.Y + cardPad.Y + topRowH * 0.5f;
            var curX       = contentX;
            DrawTagPill(tag, TagKind.ModResources, new Vector2(curX, topCenterY - pillSize.Y * 0.5f), pillSize, scale);
            curX += pillSize.X + innerGap;
            Im.Window.DrawList.Text(new Vector2(curX, topCenterY - Im.Style.TextHeight * 0.5f), titleColor, title);

            var btnY = topCenterY - Im.Style.FrameHeight * 0.5f;
            DrawModSiteButtons(message, new Vector2(start.X + availWidth - cardPad.X - buttonsW, btnY), xmaW, hsW, innerGap, wrap: false, 0f);

            var descPos = new Vector2(contentX, start.Y + cardPad.Y + topRowH + lineGap);
            DrawDescriptionText(desc, descPos, innerWidth, truncateToTwoLines: false);
        }
        else
        {
            var curY = start.Y + cardPad.Y;
            var curX = contentX;
            DrawTagPill(tag, TagKind.ModResources, new Vector2(curX, curY + (headerH - pillSize.Y) * 0.5f), pillSize, scale);
            curX += pillSize.X + innerGap;
            DrawTruncatedText(title, new Vector2(curX, curY + (headerH - Im.Style.TextHeight) * 0.5f),
                MathF.Max(1f, start.X + availWidth - cardPad.X - curX), titleColor);

            curY += headerH + lineGap;
            var descH = Im.Font.CalculateSize(desc, false, innerWidth).Y;
            DrawDescriptionText(desc, new Vector2(contentX, curY), innerWidth, truncateToTwoLines: false);

            curY += descH + lineGap;
            var wrapBtns = buttonsW > innerWidth;
            var btnX     = wrapBtns ? contentX : start.X + availWidth - cardPad.X - buttonsW;
            DrawModSiteButtons(message, new Vector2(btnX, curY), xmaW, hsW, innerGap, wrapBtns, lineGap);
        }

        AdvanceCursor(start, barHeight + gapAfter);
    }

    private static void DrawModSiteButtons(MessageService message, Vector2 pos, float xmaW, float hsW, float innerGap, bool wrap,
        float lineGap)
    {
        Im.Cursor.ScreenPosition = pos;
        if (ImEx.Icon.LabeledButton(ExternalLinkIcon, "XivModArchive##xma"u8,
                $"访问 XIV Mod Archive 模组站点\n{XivModArchiveAddress}",
                new Vector2(xmaW, Im.Style.FrameHeight), iconFlags: ImEx.Icon.IconFlags.AfterLabel))
            OpenUrl(message, XivModArchiveAddress, "XIV Mod Archive");

        Im.Cursor.ScreenPosition = wrap
            ? new Vector2(pos.X, pos.Y + Im.Style.FrameHeight + lineGap)
            : new Vector2(pos.X + xmaW + innerGap, pos.Y);
        if (ImEx.Icon.LabeledButton(ExternalLinkIcon, "Heliosphere##hs"u8,
                $"访问 Heliosphere 模组站点\n{HeliosphereAddress}\n支持通过 Heliosphere 插件一键安装模组。",
                new Vector2(hsW, Im.Style.FrameHeight), iconFlags: ImEx.Icon.IconFlags.AfterLabel))
            OpenUrl(message, HeliosphereAddress, "Heliosphere");
    }

    private static void DrawUpstreamBar(MessageService message, float availWidth, float scale)
    {
        using var idScope = Im.Id.Push("UpstreamBar"u8);

        const int copySlot = 4;
        var       tag      = "原版社群"u8;
        var       title    = "Penumbra & Glamourer Discord"u8;
        var       warning  = "仅对国际服及原版插件进行支持。"u8;
        var       copyLbl  = "复制链接"u8;

        var start      = Im.Cursor.ScreenPosition;
        var cardPad    = new Vector2(10f, 8f) * scale;
        var innerGap   = Im.Style.ItemInnerSpacing.X;
        var lineGap    = MathF.Max(4f * scale, Im.Style.ItemInnerSpacing.Y);
        var innerWidth = MathF.Max(1f, availWidth - cardPad.X * 2);

        var pillSize  = CalculatePillSize(tag, scale);
        var titleSize = Im.Font.CalculateSize(title);
        var warnIconW = WarningTriIcon.CalculateSize().X;
        var warnSize  = Im.Font.CalculateSize(warning);
        var openW     = CalculateOpenButtonWidth();
        var copyW     = CalculateCopyButtonWidth(copyLbl);
        var buttonsW  = openW + innerGap + copyW;
        var headerH   = MathF.Max(pillSize.Y, Im.Style.TextHeight);

        var warnBlockW      = warnIconW + innerGap * 0.5f + warnSize.X;
        var singleLineLeftW = pillSize.X + innerGap + titleSize.X + innerGap * 1.5f + warnBlockW;
        var titleOnlyLeftW  = pillSize.X + innerGap + titleSize.X;

        var singleRow = singleLineLeftW + 12f * scale + buttonsW <= innerWidth;
        var twoRow    = !singleRow && titleOnlyLeftW + 12f * scale + buttonsW <= innerWidth;

        var warnWrapW = MathF.Max(1f, innerWidth - warnIconW - innerGap * 0.5f);
        var warnWrapH = Im.Font.CalculateSize(warning, false, warnWrapW).Y;

        float barHeight;
        if (singleRow)
            barHeight = cardPad.Y * 2 + MathF.Max(Im.Style.FrameHeight, headerH);
        else if (twoRow)
            barHeight = cardPad.Y * 2 + MathF.Max(Im.Style.FrameHeight, headerH) + lineGap + warnWrapH;
        else
            barHeight = cardPad.Y * 2 + headerH + lineGap + warnWrapH + lineGap + Im.Style.FrameHeight;

        var rect        = Rectangle.FromSize(start, new Vector2(availWidth, barHeight));
        var rounding    = MathF.Max(Im.Style.FrameRounding, 4f * scale);
        var bgColor     = Im.Color.Get(ImGuiColor.FrameBackground, 0.18f);
        var borderColor = Im.Color.Get(ImGuiColor.Border, 0.45f);
        DrawCardSurface(rect, bgColor, borderColor, rounding, scale);

        var titleColor = BlendRgb(Im.Color.Get(ImGuiColor.Text), Im.Color.Get(ImGuiColor.TextDisabled), 0.35f);
        var warnColor  = Im.Color.Get(ImGuiColor.TextDisabled);
        var contentX   = start.X + cardPad.X;

        if (singleRow)
        {
            var centerY = start.Y + barHeight * 0.5f;
            var curX    = contentX;
            DrawTagPill(tag, TagKind.UpstreamCommunity, new Vector2(curX, centerY - pillSize.Y * 0.5f), pillSize, scale);
            curX += pillSize.X + innerGap;

            Im.Window.DrawList.Text(new Vector2(curX, centerY - Im.Style.TextHeight * 0.5f), titleColor, title);
            curX += titleSize.X + innerGap * 1.5f;

            DrawWarningInline(warning, new Vector2(curX, centerY - Im.Style.TextHeight * 0.5f), warnIconW, innerGap, warnColor);

            var btnY = centerY - Im.Style.FrameHeight * 0.5f;
            DrawUpstreamButtons(message, new Vector2(start.X + availWidth - cardPad.X - buttonsW, btnY), openW, copyW, innerGap, copySlot,
                copyLbl);
        }
        else if (twoRow)
        {
            var topRowH    = MathF.Max(Im.Style.FrameHeight, headerH);
            var topCenterY = start.Y + cardPad.Y + topRowH * 0.5f;
            var curX       = contentX;
            DrawTagPill(tag, TagKind.UpstreamCommunity, new Vector2(curX, topCenterY - pillSize.Y * 0.5f), pillSize, scale);
            curX += pillSize.X + innerGap;

            Im.Window.DrawList.Text(new Vector2(curX, topCenterY - Im.Style.TextHeight * 0.5f), titleColor, title);

            var btnY = topCenterY - Im.Style.FrameHeight * 0.5f;
            DrawUpstreamButtons(message, new Vector2(start.X + availWidth - cardPad.X - buttonsW, btnY), openW, copyW, innerGap, copySlot,
                copyLbl);

            var warnPos = new Vector2(contentX, start.Y + cardPad.Y + topRowH + lineGap);
            DrawWarningWrapped(warning, warnPos, warnIconW, innerGap, warnWrapW, warnColor);
        }
        else
        {
            var curY = start.Y + cardPad.Y;
            var curX = contentX;
            DrawTagPill(tag, TagKind.UpstreamCommunity, new Vector2(curX, curY + (headerH - pillSize.Y) * 0.5f), pillSize, scale);
            curX += pillSize.X + innerGap;
            DrawTruncatedText(title, new Vector2(curX, curY + (headerH - Im.Style.TextHeight) * 0.5f),
                MathF.Max(1f, start.X + availWidth - cardPad.X - curX), titleColor);

            curY += headerH + lineGap;
            DrawWarningWrapped(warning, new Vector2(contentX, curY), warnIconW, innerGap, warnWrapW, warnColor);

            curY += warnWrapH + lineGap;
            var btnX = MathF.Max(contentX, start.X + availWidth - cardPad.X - buttonsW);
            DrawUpstreamButtons(message, new Vector2(btnX, curY), openW, copyW, innerGap, copySlot, copyLbl);
        }

        AdvanceCursor(start, barHeight);
    }

    private static void DrawWarningInline(ReadOnlySpan<byte> warning, Vector2 pos, float warnIconW, float innerGap, Rgba32 warnColor)
    {
        var drawList = Im.Window.DrawList;
        var iconY    = pos.Y + (Im.Style.TextHeight - WarningTriIcon.CalculateSize().Y) * 0.5f;
        drawList.Text(AwesomeIcon.Font, Im.Font.CurrentSize, new Vector2(pos.X, iconY), warnColor, WarningTriIcon.Span);
        drawList.Text(new Vector2(pos.X + warnIconW + innerGap * 0.5f, pos.Y), warnColor, warning);
    }

    private static void DrawWarningWrapped(ReadOnlySpan<byte> warning, Vector2 pos, float warnIconW, float innerGap, float wrapWidth,
        Rgba32 warnColor)
    {
        var drawList = Im.Window.DrawList;
        var iconY    = pos.Y + (Im.Style.TextHeight - WarningTriIcon.CalculateSize().Y) * 0.5f;
        drawList.Text(AwesomeIcon.Font, Im.Font.CurrentSize, new Vector2(pos.X, iconY), warnColor, WarningTriIcon.Span);
        drawList.Text(Im.Font.Current, Im.Font.CurrentSize, new Vector2(pos.X + warnIconW + innerGap * 0.5f, pos.Y), warnColor, warning,
            wrapWidth);
    }

    private static void DrawUpstreamButtons(MessageService message, Vector2 pos, float openW, float copyW, float innerGap, int copySlot,
        ReadOnlySpan<byte> copyLabel)
    {
        using var colors = PushLowContrastButtonColors();
        using var border = ImStyleSingle.FrameBorderThickness.Push(MathF.Max(1f, Im.Style.GlobalScale));

        Im.Cursor.ScreenPosition = pos;
        if (ImEx.Icon.LabeledButton(ExternalLinkIcon, "打开##upstreamOpen"u8,
                $"访问国际服原版开发者支持 Discord 服务器\n{InternationalDiscordAddress}\n请注意：该频道仅支持国际服原版插件，不对国服及汉化版提供支持。",
                new Vector2(openW, Im.Style.FrameHeight), iconFlags: ImEx.Icon.IconFlags.AfterLabel))
            OpenUrl(message, InternationalDiscordAddress, "国际服原版 Discord");

        Im.Cursor.ScreenPosition = new Vector2(pos.X + openW + innerGap, pos.Y);
        DrawCopyButton(copySlot, copyLabel, InternationalDiscordAddress,
            $"复制国际服原版 Discord 邀请链接：{InternationalDiscordAddress}", copyW);
    }

    private static void DrawCopyButton(int copySlot, Utf8LabelHandler normalLabel, string copyValue, Utf8TextHandler tooltip, float width)
    {
        var isCopied = Environment.TickCount64 < CopiedUntilTicks[copySlot];
        var size     = new Vector2(width, Im.Style.FrameHeight);

        if (isCopied)
        {
            var successFg = new Rgba32(LunaStyle.SuccessForeground);
            using var copiedColors = Im.Color.Push(ImGuiColor.Button, successFg.WithAlpha(0.18f))
                .Push(ImGuiColor.ButtonHovered, successFg.WithAlpha(0.26f))
                .Push(ImGuiColor.ButtonActive, successFg.WithAlpha(0.32f))
                .Push(ImGuiColor.Border, successFg.WithAlpha(0.55f))
                .Push(ImGuiColor.Text, successFg);
            using var border = ImStyleSingle.FrameBorderThickness.Push(MathF.Max(1f, Im.Style.GlobalScale));

            if (ImEx.Icon.LabeledButton(LunaStyle.TrueIcon, "已复制##copy"u8, tooltip, size, iconFlags: ImEx.Icon.IconFlags.BeforeLabel))
                CopyToClipboard(copySlot, copyValue);
            return;
        }

        if (ImEx.Button(normalLabel, size, tooltip))
            CopyToClipboard(copySlot, copyValue);
    }

    private static void DrawDescriptionText(ReadOnlySpan<byte> text, Vector2 pos, float maxWidth, bool truncateToTwoLines)
    {
        var color = Im.Color.Get(ImGuiColor.TextDisabled);
        if (!truncateToTwoLines)
        {
            Im.Window.DrawList.Text(Im.Font.Current, Im.Font.CurrentSize, pos, color, text, maxWidth);
            return;
        }

        var size = Im.Font.CalculateSize(text, false, maxWidth);
        if (size.Y <= Im.Style.TextHeight * 2.15f)
        {
            Im.Window.DrawList.Text(Im.Font.Current, Im.Font.CurrentSize, pos, color, text, maxWidth);
            return;
        }

        // Fall back to single-line truncation + hover tooltip if a narrow card would wrap past 2 lines.
        DrawTruncatedText(text, pos, maxWidth, color);
    }

    private static void DrawTruncatedText(ReadOnlySpan<byte> text, Vector2 pos, float maxWidth, Rgba32 color,
        Utf8TextHandler fullTooltip = default)
    {
        if (maxWidth <= 0)
            return;

        var fullSize = Im.Font.CalculateSize(text);
        if (fullSize.X <= maxWidth)
        {
            Im.Window.DrawList.Text(pos, color, text);
            return;
        }

        var ellipsis      = "..."u8;
        var ellipsisWidth = Im.Font.CalculateSize(ellipsis).X;
        var targetWidth   = MathF.Max(0f, maxWidth - ellipsisWidth);

        var fitLen = 0;
        var i      = 0;
        while (i < text.Length)
        {
            var next = i + 1;
            while (next < text.Length && (text[next] & 0xC0) == 0x80)
                ++next;

            if (Im.Font.CalculateSize(text[..next]).X > targetWidth)
                break;

            fitLen = next;
            i      = next;
        }

        var drawList = Im.Window.DrawList;
        if (fitLen > 0)
        {
            var prefix = text[..fitLen];
            drawList.Text(pos, color, prefix);
            var prefixW = Im.Font.CalculateSize(prefix).X;
            drawList.Text(new Vector2(pos.X + prefixW, pos.Y), color, ellipsis);
        }
        else
        {
            drawList.Text(pos, color, ellipsis);
        }

        var rect = Rectangle.FromSize(pos, new Vector2(maxWidth, Im.Style.TextHeight));
        if (Im.Mouse.IsHoveringRectangle(rect))
        {
            if (fullTooltip.GetSpan(out var tipSpan) && tipSpan.Length > 0)
                Im.Tooltip.Set(tipSpan);
            else
                Im.Tooltip.Set(text);
        }
    }

    private static void DrawTagPill(ReadOnlySpan<byte> text, TagKind kind, Vector2 pos, Vector2 size, float scale)
    {
        var accent   = GetTagAccent(kind);
        var rounding = MathF.Max(Im.Style.FrameRounding * 0.85f, 3f * scale);
        var rect     = Rectangle.FromSize(pos, size);

        var muted       = kind is TagKind.UpstreamCommunity or TagKind.ModResources;
        var bgColor     = muted ? accent.WithAlpha(0.14f) : accent.WithAlpha(0.18f);
        var borderColor = muted ? accent.WithAlpha(0.32f) : accent.WithAlpha(0.40f);
        var textColor   = muted
            ? Im.Color.Get(ImGuiColor.TextDisabled)
            : BlendRgb(accent.FullAlpha(), Im.Color.Get(ImGuiColor.Text), 0.35f);

        var drawList = Im.Window.DrawList;
        drawList.Shape.RectangleFilled(rect, bgColor, rounding, ImDrawFlagsRectangle.RoundCornersAll);
        drawList.Shape.Rectangle(rect, borderColor, rounding, ImDrawFlagsRectangle.RoundCornersAll, MathF.Max(1f, scale));

        var textSize = Im.Font.CalculateSize(text);
        var textPos  = pos + (size - textSize) * 0.5f;
        drawList.Text(textPos, textColor, text);
    }

    private static void DrawCardSurface(in Rectangle rect, Rgba32 bgColor, Rgba32 borderColor, float rounding, float scale)
    {
        var drawList = Im.Window.DrawList;
        drawList.Shape.RectangleFilled(rect, bgColor, rounding, ImDrawFlagsRectangle.RoundCornersAll);
        drawList.Shape.Rectangle(rect, borderColor, rounding, ImDrawFlagsRectangle.RoundCornersAll, MathF.Max(1f, scale));
    }

    private static Vector2 CalculatePillSize(ReadOnlySpan<byte> text, float scale)
    {
        var textSize = Im.Font.CalculateSize(text);
        return textSize + new Vector2(12f, 4f) * scale;
    }

    private static float CalculateOpenButtonWidth()
        => CalculateOpenButtonWidth("打开"u8);

    private static float CalculateOpenButtonWidth(ReadOnlySpan<byte> openLabel)
        => ImEx.Icon.CalculateLabeledButtonSize(ExternalLinkIcon, openLabel).X;

    private static float CalculateCopyButtonWidth(ReadOnlySpan<byte> normalLabel)
    {
        var normalW = Im.Font.CalculateButtonSize(normalLabel).X;
        var copiedW = ImEx.Icon.CalculateLabeledButtonSize(LunaStyle.TrueIcon, "已复制"u8).X;
        return MathF.Max(normalW, copiedW);
    }

    private static float CalculateCardButtonsWidth(in CommunityCard card)
    {
        var copyW = CalculateCopyButtonWidth(card.CopyLabel.Span);
        return card.Url is null ? copyW : CalculateOpenButtonWidth(card.OpenLabel.Span) + Im.Style.ItemInnerSpacing.X + copyW;
    }

    private static Rgba32 GetThemeAccent()
        => Im.Color.Get(ImGuiColor.CheckMark).FullAlpha();

    private static Rgba32 GetTagAccent(TagKind kind)
        => kind switch
        {
            TagKind.FeaturedCommunity => GetThemeAccent(),
            TagKind.ModCommunity      => Im.Color.Get(ImGuiColor.HeaderActive),
            TagKind.RelatedCommunity  => new Rgba32(LunaStyle.InfoForeground),
            TagKind.ModResources      => Im.Color.Get(ImGuiColor.TextDisabled),
            TagKind.UpstreamCommunity => Im.Color.Get(ImGuiColor.TextDisabled),
            _                         => Im.Color.Get(ImGuiColor.TextDisabled),
        };

    private static Im.ColorDisposable PushLowContrastButtonColors()
        => Im.Color.Push(ImGuiColor.Button, Im.Color.Get(ImGuiColor.FrameBackground, 0.30f))
            .Push(ImGuiColor.ButtonHovered, Im.Color.Get(ImGuiColor.FrameBackgroundHovered, 0.50f))
            .Push(ImGuiColor.ButtonActive, Im.Color.Get(ImGuiColor.FrameBackgroundActive, 0.65f))
            .Push(ImGuiColor.Border, Im.Color.Get(ImGuiColor.Border, 0.50f))
            .Push(ImGuiColor.Text, BlendRgb(Im.Color.Get(ImGuiColor.Text), Im.Color.Get(ImGuiColor.TextDisabled), 0.45f));

    private static Rgba32 BlendRgb(Rgba32 a, Rgba32 b, float t)
    {
        var inv = 1f - t;
        var r   = (byte)Math.Clamp(a.R * inv + b.R * t, 0f, 255f);
        var g   = (byte)Math.Clamp(a.G * inv + b.G * t, 0f, 255f);
        var bl  = (byte)Math.Clamp(a.B * inv + b.B * t, 0f, 255f);
        return new Rgba32(r, g, bl, 0xFF);
    }

    private static void AdvanceCursor(Vector2 startScreenPos, float height)
    {
        Im.Cursor.ScreenPosition = new Vector2(startScreenPos.X, startScreenPos.Y + height);
        Im.Dummy(Vector2.Zero);
    }

    private static void CopyToClipboard(int copySlot, string value)
    {
        try
        {
            Im.Clipboard.Set(value);
            CopiedUntilTicks[copySlot] = Environment.TickCount64 + CopyFeedbackDurationMs;
        }
        catch
        {
            // Ignored.
        }
    }

    private static void OpenUrl(MessageService message, string address, string name)
    {
        try
        {
            Process.Start(new ProcessStartInfo(address)
            {
                UseShellExecute = true,
            });
        }
        catch
        {
            message.NotificationMessage($"无法在外部浏览器中打开 {name} 链接：{address}", NotificationType.Error);
        }
    }
}
