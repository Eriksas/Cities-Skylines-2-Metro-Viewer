using System.Globalization;
using System.Text;
using MetroDiagram.Core.Models;
using MetroDiagram.Engine;

namespace MetroDiagram.Rendering;

public sealed partial class MetroSvgRenderer
{
    private const double PathPointDuplicateEpsilon = 0.001;

    // Layout geometry is deterministic for a given (document, options-minus-overrides)
    // pair, and manual-edit overrides are applied AFTER the layout solver runs.
    // A single-entry cache therefore lets override-only re-renders (the Viewer's
    // editing loop) skip the layout solver entirely. Downstream code never mutates
    // the cached collections: overrides go onto copies, everything else reads.
    // Not thread-safe; callers must not run two Renders on one instance concurrently.
    private MetroExportDocument? _geometryCacheDocument;
    private GeometryCacheKey? _geometryCacheKey;
    private RenderGeometry _geometryCacheValue;
    private List<string> _geometryCacheWarnings = [];

    public SvgRenderResult Render(MetroExportDocument document, SvgRenderOptions? options = null)
    {
        options ??= new SvgRenderOptions();
        options = ApplyLayoutPresentationDefaults(options);
        List<string> warnings = [];

        MetroNetwork network = document.Network ?? new MetroNetwork();
        IntercityRenderContext intercityContext = PrepareIntercityRenderContext(network, options, warnings);
        List<MetroStation> stations = intercityContext.Stations;
        List<MetroLine> lines = intercityContext.Lines;
        Dictionary<string, MetroStation> stationsById = stations
            .Where(station => !string.IsNullOrWhiteSpace(station.Id))
            .GroupBy(station => station.Id!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        List<DisplayLineFamily> displayFamilies = DisplayLineFamilyResolver.Resolve(lines, stationsById, options.EnableServiceFamilyMerge);
        options = ApplyNetworkPresentationDefaults(options, displayFamilies, stations.Count);
        options = ApplyMixedModeLegendDefaults(options, displayFamilies);
        if (IsAnnealFamilyLayout(options))
        {
            AdaptCanvasHeightToNetwork(options, stations);
        }

        bool hasLegend = displayFamilies.Count > 0;
        RenderGeometry geometry = GetOrCreateRenderGeometry(
            document,
            stations,
            lines,
            displayFamilies,
            stationsById,
            intercityContext.Routes,
            options,
            hasLegend,
            warnings);
        geometry = ApplyLayoutOverridesToGeometry(geometry, options, warnings);
        StationRouteAnchorMap stationAnchors = ResolveStationRouteAnchors(stations, displayFamilies, stationsById, geometry, options, warnings);
        Dictionary<string, SvgPoint> stationPoints = stationAnchors.Points;
        HashSet<string> terminalStationIds = GetTerminalStationIds(lines, stationsById);
        StringBuilder svg = new();

        AppendHeader(svg, document, options);
        AppendEmptyNotice(svg, stations, lines, options);
        Dictionary<string, StationMarker> markers = AppendRoutes(svg, stations, displayFamilies, stationsById, stationPoints, terminalStationIds, geometry, options, hasLegend, warnings);
        stationPoints = MoveStationsToMarkers(stationPoints, markers);
        AppendVirtualTransferHints(svg, stations, stationPoints, options);
        AppendStations(svg, stations, stationPoints, markers, stationAnchors.Anchors, geometry.SchematicStationAdjustments, geometry.SchematicV2DenseStationPairs, terminalStationIds, options);
        AppendMapIcons(svg, options);
        AppendLabels(svg, stations, displayFamilies, stationPoints, markers, stationAnchors.Anchors, geometry.SchematicStationAdjustments, terminalStationIds, options, hasLegend);
        AppendLegend(svg, SortFamiliesForLegend(displayFamilies), options, hasLegend);
        AppendFooter(svg, options);

        return new SvgRenderResult(svg.ToString(), warnings, ComputeRenderLayoutScore(displayFamilies, stationPoints, options));
    }

    private RenderGeometry GetOrCreateRenderGeometry(
        MetroExportDocument document,
        List<MetroStation> stations,
        List<MetroLine> lines,
        List<DisplayLineFamily> displayFamilies,
        Dictionary<string, MetroStation> stationsById,
        Dictionary<string, IntercityClippedGeometry> intercityRoutes,
        SvgRenderOptions options,
        bool hasLegend,
        List<string> warnings)
    {
        GeometryCacheKey cacheKey = BuildGeometryCacheKey(options, hasLegend);
        if (ReferenceEquals(_geometryCacheDocument, document)
            && _geometryCacheKey == cacheKey)
        {
            // Replay the layout warnings (e.g. the anneal audit line) so a cache
            // hit is indistinguishable from a fresh layout run.
            warnings.AddRange(_geometryCacheWarnings);
            return _geometryCacheValue;
        }

        CanonicalSchematicNetwork? canonicalNetwork = UsesSchematicMapEngine(options.LayoutMode)
            ? CanonicalSchematicNetworkBuilder.Build(document, options.EnableServiceFamilyMerge)
            : null;

        List<string> layoutWarnings = [];
        RenderGeometry geometry = CreateRenderGeometry(
            stations,
            lines,
            displayFamilies,
            canonicalNetwork,
            stationsById,
            intercityRoutes,
            options,
            hasLegend,
            layoutWarnings);
        warnings.AddRange(layoutWarnings);

        _geometryCacheDocument = document;
        _geometryCacheKey = cacheKey;
        _geometryCacheValue = geometry;
        _geometryCacheWarnings = layoutWarnings;
        return geometry;
    }

    // Every option that can influence CreateRenderGeometry's output, EXCEPT
    // LayoutOverrides (applied after layout, must not invalidate the cache).
    private static GeometryCacheKey BuildGeometryCacheKey(SvgRenderOptions options, bool hasLegend)
    {
        return new GeometryCacheKey(
            options.LayoutMode,
            options.MapStyle,
            options.Width,
            options.Height,
            options.Padding,
            options.Margin,
            options.LegendWidth,
            options.LegendGap,
            options.LineWidth,
            options.StationRadius,
            options.InterchangeStationRadius,
            options.LabelFontSize,
            options.LegendLabelFontSize,
            options.LabelGap,
            options.EnableCenterExpansion,
            options.CenterExpansionStrength,
            options.GridSize,
            options.UsePathPoints,
            options.PathPointSimplificationEnabled,
            options.PathPointSimplificationTolerance,
            options.MinPathSegmentLength,
            options.AdaptivePathPointSimplificationEnabled,
            options.EnableServiceFamilyMerge,
            options.SchematicMinimumStationSpacing,
            options.CompactTransitMapFrame,
            options.EnableSchematicMapOctilinearNormalization,
            options.SchematicMapOctilinearSnapAngleDegrees,
            options.EnableSchematicMapSimpleRunLinearization,
            options.SchematicMapPreferredStationSpacing,
            options.EnableSchematicMapLocalClearance,
            options.SchematicMapLocalClearanceDistance,
            options.EnableSchematicMapSyntheticBends,
            options.SchematicMapSyntheticBendMinimumLength,
            options.EnableIntercityRail,
            hasLegend);
    }

    private static RenderGeometry CreateRenderGeometry(
        List<MetroStation> stations,
        List<MetroLine> lines,
        List<DisplayLineFamily> displayFamilies,
        CanonicalSchematicNetwork? canonicalNetwork,
        Dictionary<string, MetroStation> stationsById,
        Dictionary<string, IntercityClippedGeometry> intercityRoutes,
        SvgRenderOptions options,
        bool reserveLegendSpace,
        List<string> warnings)
    {
        List<SourceStationPoint> sourcePoints = stations
            .Where(station => !string.IsNullOrWhiteSpace(station.Id) && station.Position is not null)
            .Select(station => new SourceStationPoint(station.Id!, station.Position!.X, station.Position.Z))
            .ToList();

        List<SourceCoordinate> sourceCoordinates = sourcePoints
            .Select(point => new SourceCoordinate(point.X, point.Z))
            .ToList();

        if (options.LayoutMode == SvgLayoutMode.Geographic && options.UsePathPoints)
        {
            sourceCoordinates.AddRange(lines
                .Where(line => !IsIntercityLine(line))
                .SelectMany(line => GetRenderablePathPoints(line, options))
                .Select(point => new SourceCoordinate(point.X, point.Z)));
        }

        sourceCoordinates.AddRange(intercityRoutes.Values
            .SelectMany(route => route.Polylines)
            .SelectMany(polyline => polyline)
            .Select(point => new SourceCoordinate(point.X, point.Z)));

        CoordinateProjector? projector = CoordinateProjector.Create(sourceCoordinates, options, reserveLegendSpace);
        if (projector is null)
        {
            return new RenderGeometry([], null, [], [], null, null, intercityRoutes);
        }

        Dictionary<string, SvgPoint> points = new(StringComparer.Ordinal);
        foreach (SourceStationPoint station in sourcePoints)
        {
            if (points.ContainsKey(station.Id))
            {
                continue;
            }

            points[station.Id] = projector.Project(station.X, station.Z);
        }

        if (IsAnnealFamilyLayout(options))
        {
            SchematicLayoutResult annealLayout = ApplySchematicAnnealLayout(points, displayFamilies, options, reserveLegendSpace, warnings);
            // Before the fit, so the fit sees the bounds the snap produces -- it
            // grows the content box, and fitting first leaves stations outside it.
            // Beta only. Relief first: it moves stations off their headings by
            // design, and the snap is what puts them back. The other order fights
            // constraints that are already established.
            Dictionary<string, SvgPoint> relievedPoints = IsBetaLayout(options)
                ? ApplyDensityRelief(annealLayout.Points, options, warnings)
                : annealLayout.Points;
            Dictionary<string, SvgPoint> snappedPoints = IsBetaLayout(options)
                ? ApplyOctilinearSnap(relievedPoints, displayFamilies, options, warnings)
                : relievedPoints;
            // Shrink-to-fit here: the snap changes the content box, and refusing
            // to shrink put a station label over the header banner on two corpus
            // networks.
            Dictionary<string, SvgPoint> fittedPoints = FitPointsToBounds(
                snappedPoints, stations, options, reserveLegendSpace, allowShrink: IsBetaLayout(options));
            return new RenderGeometry(fittedPoints, projector, annealLayout.Adjustments, [], null, null, intercityRoutes);
        }

        if (UsesSchematicMapEngine(options.LayoutMode))
        {
            SvgRenderOptions canonicalOptions = CreateSchematicV2CanonicalOptions(options);
            CoordinateProjector canonicalProjector = CoordinateProjector.Create(sourceCoordinates, canonicalOptions, reserveLegendSpace) ?? projector;
            Dictionary<string, SvgPoint> canonicalPoints = new(StringComparer.Ordinal);
            foreach (SourceStationPoint station in sourcePoints)
            {
                if (canonicalPoints.ContainsKey(station.Id))
                {
                    continue;
                }

                canonicalPoints[station.Id] = canonicalProjector.Project(station.X, station.Z);
            }

            SchematicLayoutResult canonicalLayout = ApplySchematicV2Layout(
                canonicalPoints,
                canonicalProjector,
                canonicalPoints,
                canonicalProjector,
                displayFamilies,
                canonicalNetwork,
                stationsById,
                canonicalOptions,
                reserveLegendSpace,
                warnings);
            SchematicLayoutResult targetLayout = ScaleSchematicV2LayoutToTarget(canonicalLayout, canonicalOptions, options, reserveLegendSpace);
            Dictionary<string, SvgPoint> fittedV2Points = FitPointsToBounds(targetLayout.Points, stations, options, reserveLegendSpace);
            return new RenderGeometry(
                fittedV2Points,
                projector,
                targetLayout.Adjustments,
                targetLayout.DenseStationPairs,
                targetLayout.RouteGuideByFamily,
                targetLayout.RouteGuideMetadataByFamily,
                intercityRoutes);
        }

        return new RenderGeometry(points, projector, [], [], null, null, intercityRoutes);
    }

    // A fixed landscape canvas letterboxes a squarer network: the layout fills
    // the header/footer-bounded height and leaves symmetric side margins.
    // Adapt the canvas HEIGHT (width stays fixed) so the drawing area matches
    // the network's geographic aspect ratio; the layout then fills both axes
    // instead of only the height. Uses the geographic station bounding box as a
    // proxy because it precedes the anneal, which anchors to that geometry.
    private static void AdaptCanvasHeightToNetwork(SvgRenderOptions options, List<MetroStation> stations)
    {
        double minX = double.MaxValue;
        double maxX = double.MinValue;
        double minZ = double.MaxValue;
        double maxZ = double.MinValue;
        int count = 0;
        foreach (MetroStation station in stations)
        {
            if (station.Position is null)
            {
                continue;
            }

            minX = Math.Min(minX, station.Position.X);
            maxX = Math.Max(maxX, station.Position.X);
            minZ = Math.Min(minZ, station.Position.Z);
            maxZ = Math.Max(maxZ, station.Position.Z);
            count++;
        }

        double geoWidth = maxX - minX;
        double geoHeight = maxZ - minZ;
        if (count < 2 || geoWidth < 0.001 || geoHeight < 0.001)
        {
            return;
        }

        int padding = options.EffectivePadding;
        double drawWidth = options.Width - 2.0 * padding;
        if (drawWidth < 1)
        {
            return;
        }

        double headerReserve = GetTransitMapHeaderHeight(options) + padding * 0.55;
        double footerReserve = GetTransitMapFooterHeight(options) + padding * 0.45;
        double desiredDrawHeight = drawWidth / (geoWidth / geoHeight);
        double newHeight = Math.Clamp(desiredDrawHeight + headerReserve + footerReserve, options.Width * 0.6, options.Width * 1.5);
        options.Height = (int)Math.Round(newHeight);
    }

    // Schematic layouts relocate stations after projection, so their final
    // bounding box can sit off-center and under-fill the canvas. Uniformly
    // scale the layout up to fill the drawing area (angles, octilinearity,
    // crossings, and bend counts are all preserved because it is a uniform
    // similarity transform; station spacing only grows) and center it. A label
    // margin is reserved so scaled-out stations keep room for their names.
    /// <summary>Both modes that run the annealer: the shipped one and the beta.</summary>
    private static bool IsAnnealFamilyLayout(SvgRenderOptions options)
    {
        return options.LayoutMode is SvgLayoutMode.SchematicAnneal or SvgLayoutMode.SchematicBeta;
    }

    /// <summary>
    /// The beta layout, which adds the octilinear snap, density relief, corridor
    /// lanes and straight runs through plain stops on top of the annealed layout.
    /// </summary>
    private static bool IsBetaLayout(SvgRenderOptions options)
    {
        return options.LayoutMode == SvgLayoutMode.SchematicBeta;
    }

    private static Dictionary<string, SvgPoint> FitPointsToBounds(
        Dictionary<string, SvgPoint> points,
        List<MetroStation> stations,
        SvgRenderOptions options,
        bool reserveLegendSpace,
        bool allowShrink = false)
    {
        if (points.Count == 0)
        {
            return points;
        }

        double minX = double.MaxValue;
        double minY = double.MaxValue;
        double maxX = double.MinValue;
        double maxY = double.MinValue;
        foreach (SvgPoint point in points.Values)
        {
            minX = Math.Min(minX, point.X);
            maxX = Math.Max(maxX, point.X);
            minY = Math.Min(minY, point.Y);
            maxY = Math.Max(maxY, point.Y);
        }

        double bboxWidth = maxX - minX;
        double bboxHeight = maxY - minY;
        SvgRect bounds = CreateGeometryBounds(options, reserveLegendSpace);

        // Reserve room for station labels so filling the canvas does not push
        // outer names past the edge. Labels hug their station, so a partial
        // reserve of the widest name (placement already flips crowded labels to
        // the other side) balances fill against readability.
        double maxLabelWidth = 0;
        foreach (MetroStation station in stations)
        {
            string name = station.Name ?? string.Empty;
            if (name.Length > 0)
            {
                maxLabelWidth = Math.Max(maxLabelWidth, EstimateTextWidth(name, options.LabelFontSize));
            }
        }

        // Labels are clamped to the allowed bounds by the placement pass, so a
        // modest reserve keeps outer names readable without wasting fill.
        SvgVisualStyle visualStyle = SvgVisualStyle.From(options);
        double horizontalReserve = maxLabelWidth * 0.35 + options.LabelGap + visualStyle.InterchangeMarkerRadius;
        // A label sitting above the topmost station needs the marker radius, the
        // gap, and a line of type -- 0.9 of the font size and a radius was short
        // by about a third, which left the corpus with as little as 23px of
        // headroom under the banner even before the octilinear snap. The snap
        // then pushed two networks past it, one of them into an actual overlap.
        double verticalReserve = visualStyle.InterchangeMarkerRadius + options.LabelGap + options.LabelFontSize;

        double availableWidth = bounds.Right - bounds.Left - 2 * horizontalReserve;
        double availableHeight = bounds.Bottom - bounds.Top - 2 * verticalReserve;

        double scale = 1.0;
        if (bboxWidth > 0.001 && bboxHeight > 0.001 && availableWidth > 0 && availableHeight > 0)
        {
            // Cap growth so a sparse network is not ballooned past a natural
            // size. Shrinking used to be forbidden on the grounds that it wastes
            // space -- true only while the content is smaller than the canvas. A
            // ratio below one means it is *larger*, and refusing to shrink then
            // does not save space, it pushes content off the page: it put a
            // station label over the header banner on two corpus networks.
            scale = Math.Min(availableWidth / bboxWidth, availableHeight / bboxHeight);
            // Growth is capped so a sparse network is not ballooned past a natural
            // size. Shrinking is only offered where it was shown to be needed:
            // the other layout modes carry absolute thresholds of their own -- the
            // synthetic-bend minimum length, for one -- and quietly rescaling
            // under them changes what they produce.
            scale = allowShrink ? Math.Min(scale, 2.5) : Math.Clamp(scale, 1.0, 2.5);
        }

        double sourceCenterX = (minX + maxX) / 2;
        double sourceCenterY = (minY + maxY) / 2;
        double targetCenterX = (bounds.Left + bounds.Right) / 2;
        double targetCenterY = (bounds.Top + bounds.Bottom) / 2;

        if (Math.Abs(scale - 1.0) < 0.001
            && Math.Abs(targetCenterX - sourceCenterX) < 0.001
            && Math.Abs(targetCenterY - sourceCenterY) < 0.001)
        {
            return points;
        }

        Dictionary<string, SvgPoint> transformed = new(points.Count, StringComparer.Ordinal);
        foreach ((string id, SvgPoint point) in points)
        {
            transformed[id] = new SvgPoint(
                targetCenterX + (point.X - sourceCenterX) * scale,
                targetCenterY + (point.Y - sourceCenterY) * scale);
        }

        return transformed;
    }

    private static RenderGeometry ApplyLayoutOverridesToGeometry(
        RenderGeometry geometry,
        SvgRenderOptions options,
        List<string> warnings)
    {
        LayoutOverrideDocument? overrides = options.LayoutOverrides;
        if (overrides is null || overrides.Stations.Count == 0)
        {
            return geometry;
        }

        Dictionary<string, SvgPoint> points = new(geometry.StationPoints, StringComparer.Ordinal);
        Dictionary<string, SchematicStationAdjustment> adjustments = new(geometry.SchematicStationAdjustments, StringComparer.Ordinal);
        int appliedCount = 0;
        int skippedCount = 0;

        foreach ((string stationId, StationLayoutOverride stationOverride) in overrides.Stations)
        {
            if (string.IsNullOrWhiteSpace(stationId) || !stationOverride.Enabled)
            {
                continue;
            }

            if (!points.TryGetValue(stationId, out SvgPoint current))
            {
                skippedCount++;
                continue;
            }

            SvgPoint adjusted = ApplyPointOverride(current, stationOverride.X, stationOverride.Y, stationOverride.Dx, stationOverride.Dy);
            if (Distance(current, adjusted) <= 0.001)
            {
                continue;
            }

            SvgPoint original = adjustments.TryGetValue(stationId, out SchematicStationAdjustment existingAdjustment)
                ? existingAdjustment.OriginalPoint
                : current;
            points[stationId] = adjusted;
            adjustments[stationId] = new SchematicStationAdjustment(
                stationId,
                original,
                adjusted,
                Distance(original, adjusted),
                "layout-override");
            appliedCount++;
        }

        if (appliedCount > 0 || skippedCount > 0)
        {
            warnings.Add($"Layout overrides: applied station overrides: {appliedCount}; skipped station overrides: {skippedCount}.");
        }

        return geometry with
        {
            StationPoints = points,
            SchematicStationAdjustments = adjustments
        };
    }

    private static SvgPoint ApplyPointOverride(
        SvgPoint current,
        double? x,
        double? y,
        double? dx,
        double? dy)
    {
        double adjustedX = x ?? current.X;
        double adjustedY = y ?? current.Y;
        adjustedX += dx ?? 0;
        adjustedY += dy ?? 0;
        return new SvgPoint(adjustedX, adjustedY);
    }

    private static SvgRenderOptions ApplyLayoutPresentationDefaults(SvgRenderOptions options)
    {
        if (options.LayoutMode is not (SvgLayoutMode.SchematicMap or SvgLayoutMode.SchematicAnneal or SvgLayoutMode.SchematicBeta))
        {
            return options;
        }

        return new SvgRenderOptions
        {
            LayoutMode = options.LayoutMode,
            MapStyle = options.MapStyle == SvgMapStyle.Auto ? SvgMapStyle.TransitMap : options.MapStyle,
            Width = options.Width,
            Height = options.Height,
            Padding = options.Padding,
            Margin = options.Margin,
            LegendWidth = options.LegendWidth,
            LegendGap = options.LegendGap,
            LineWidth = options.LineWidth,
            StationRadius = Math.Max(options.StationRadius, 6.6),
            InterchangeStationRadius = Math.Max(options.InterchangeStationRadius, 11.0),
            LabelFontSize = Math.Max(options.LabelFontSize, 14),
            LegendLabelFontSize = Math.Max(options.LegendLabelFontSize, 18),
            LabelGap = Math.Max(options.LabelGap, 15),
            EnableCenterExpansion = options.EnableCenterExpansion,
            CenterExpansionStrength = options.CenterExpansionStrength,
            GridSize = options.GridSize,
            HideGenericStationLabels = options.HideGenericStationLabels,
            EnableVirtualTransferHints = options.EnableVirtualTransferHints,
            HideCrowdedLabels = options.HideCrowdedLabels,
            AlwaysShowInterchanges = options.AlwaysShowInterchanges,
            AlwaysShowTerminals = options.AlwaysShowTerminals,
            UsePathPoints = true,
            PathPointSimplificationEnabled = options.PathPointSimplificationEnabled,
            PathPointSimplificationTolerance = options.PathPointSimplificationTolerance,
            MinPathSegmentLength = options.MinPathSegmentLength,
            AdaptivePathPointSimplificationEnabled = options.AdaptivePathPointSimplificationEnabled,
            EnableParallelCorridorOffset = options.EnableParallelCorridorOffset,
            EnableServiceFamilyMerge = options.EnableServiceFamilyMerge,
            EnableSharedCorridorCompositeStroke = options.EnableSharedCorridorCompositeStroke,
            EnableExpressCenterStripe = true,
            EnableRouteCornerRounding = options.EnableRouteCornerRounding,
            EnableOctilinearSnap = options.EnableOctilinearSnap,
            EnableDensityRelief = options.EnableDensityRelief,
            EnableStationStraightRuns = options.EnableStationStraightRuns,
            DensityReliefExponent = options.DensityReliefExponent,
            LayoutOverrides = options.LayoutOverrides,
            EnableStationRouteAnchoring = options.EnableStationRouteAnchoring,
            StationRouteAnchorMaxDistance = options.StationRouteAnchorMaxDistance,
            StationRouteAnchorMultiFamilyMaxSpread = options.StationRouteAnchorMultiFamilyMaxSpread,
            SchematicMinimumStationSpacing = options.SchematicMinimumStationSpacing,
            CompactTransitMapFrame = options.CompactTransitMapFrame,
            EnableSchematicMapOctilinearNormalization = true,
            SchematicMapOctilinearSnapAngleDegrees = options.SchematicMapOctilinearSnapAngleDegrees,
            EnableSchematicMapSimpleRunLinearization = true,
            SchematicMapPreferredStationSpacing = options.SchematicMapPreferredStationSpacing,
            EnableSchematicMapLocalClearance = true,
            SchematicMapLocalClearanceDistance = options.SchematicMapLocalClearanceDistance,
            // Anneal output is already octilinear, so synthetic doglegs are not
            // needed; keeping route polylines as pure station-to-station segments
            // also makes parallel-corridor offsetting clean.
            EnableSchematicMapSyntheticBends = !IsAnnealFamilyLayout(options),
            SchematicMapSyntheticBendMinimumLength = Math.Min(options.SchematicMapSyntheticBendMinimumLength, 140)
        };
    }

    private static SvgRenderOptions ApplyNetworkPresentationDefaults(
        SvgRenderOptions options,
        IReadOnlyList<DisplayLineFamily> displayFamilies,
        int stationCount)
    {
        if (!IsSchematicMapLayout(options))
        {
            return options;
        }

        options.CompactTransitMapFrame = ShouldUseCompactTransitMapFrame(displayFamilies, stationCount);
        return options;
    }

    private static SvgRenderOptions ApplyMixedModeLegendDefaults(
        SvgRenderOptions options,
        IReadOnlyList<DisplayLineFamily> displayFamilies)
    {
        bool hasMetro = displayFamilies.Any(family => !IsIntercityFamily(family));
        bool hasIntercity = displayFamilies.Any(IsIntercityFamily);
        if (!hasMetro || !hasIntercity || IsTransitMapStyle(options))
        {
            return options;
        }

        int parallelLegendWidth = Math.Min(
            Math.Max(options.LegendWidth, 420),
            Math.Max(options.LegendWidth, options.Width / 2));
        if (parallelLegendWidth == options.LegendWidth)
        {
            return options;
        }

        return new SvgRenderOptions
        {
            LayoutMode = options.LayoutMode,
            MapStyle = options.MapStyle,
            Width = options.Width,
            Height = options.Height,
            Padding = options.Padding,
            Margin = options.Margin,
            LegendWidth = parallelLegendWidth,
            LegendGap = options.LegendGap,
            LineWidth = options.LineWidth,
            StationRadius = options.StationRadius,
            InterchangeStationRadius = options.InterchangeStationRadius,
            LabelFontSize = options.LabelFontSize,
            LegendLabelFontSize = options.LegendLabelFontSize,
            LabelGap = options.LabelGap,
            EnableCenterExpansion = options.EnableCenterExpansion,
            CenterExpansionStrength = options.CenterExpansionStrength,
            GridSize = options.GridSize,
            HideGenericStationLabels = options.HideGenericStationLabels,
            EnableVirtualTransferHints = options.EnableVirtualTransferHints,
            HideCrowdedLabels = options.HideCrowdedLabels,
            AlwaysShowInterchanges = options.AlwaysShowInterchanges,
            AlwaysShowTerminals = options.AlwaysShowTerminals,
            UsePathPoints = options.UsePathPoints,
            PathPointSimplificationEnabled = options.PathPointSimplificationEnabled,
            PathPointSimplificationTolerance = options.PathPointSimplificationTolerance,
            MinPathSegmentLength = options.MinPathSegmentLength,
            AdaptivePathPointSimplificationEnabled = options.AdaptivePathPointSimplificationEnabled,
            EnableParallelCorridorOffset = options.EnableParallelCorridorOffset,
            EnableServiceFamilyMerge = options.EnableServiceFamilyMerge,
            EnableSharedCorridorCompositeStroke = options.EnableSharedCorridorCompositeStroke,
            EnableExpressCenterStripe = options.EnableExpressCenterStripe,
            EnableRouteCornerRounding = options.EnableRouteCornerRounding,
            EnableOctilinearSnap = options.EnableOctilinearSnap,
            EnableDensityRelief = options.EnableDensityRelief,
            EnableStationStraightRuns = options.EnableStationStraightRuns,
            DensityReliefExponent = options.DensityReliefExponent,
            EnableIntercityRail = options.EnableIntercityRail,
            LayoutOverrides = options.LayoutOverrides,
            EnableStationRouteAnchoring = options.EnableStationRouteAnchoring,
            StationRouteAnchorMaxDistance = options.StationRouteAnchorMaxDistance,
            StationRouteAnchorMultiFamilyMaxSpread = options.StationRouteAnchorMultiFamilyMaxSpread,
            SchematicMinimumStationSpacing = options.SchematicMinimumStationSpacing,
            CompactTransitMapFrame = options.CompactTransitMapFrame,
            EnableSchematicMapOctilinearNormalization = options.EnableSchematicMapOctilinearNormalization,
            SchematicMapOctilinearSnapAngleDegrees = options.SchematicMapOctilinearSnapAngleDegrees,
            EnableSchematicMapSimpleRunLinearization = options.EnableSchematicMapSimpleRunLinearization,
            SchematicMapPreferredStationSpacing = options.SchematicMapPreferredStationSpacing,
            EnableSchematicMapLocalClearance = options.EnableSchematicMapLocalClearance,
            SchematicMapLocalClearanceDistance = options.SchematicMapLocalClearanceDistance,
            EnableSchematicMapSyntheticBends = options.EnableSchematicMapSyntheticBends,
            SchematicMapSyntheticBendMinimumLength = options.SchematicMapSyntheticBendMinimumLength
        };
    }

    private static bool ShouldUseCompactTransitMapFrame(IReadOnlyList<DisplayLineFamily> displayFamilies, int stationCount)
    {
        return displayFamilies.Count is > 0 and <= 4
            && stationCount <= 40
            && !displayFamilies.Any(family => family.Variants.Count > 1);
    }

    /// <summary>
    /// Modes drawn by the topology-first layout engine in
    /// <c>MetroSvgRenderer.SchematicV2.cs</c>. Only <see cref="SvgLayoutMode.SchematicMap"/>
    /// is left since <c>schematic-v2</c> retired, but the engine is a mode selector
    /// rather than a mode, so the predicate stays.
    /// </summary>
    private static bool UsesSchematicMapEngine(SvgLayoutMode layoutMode)
    {
        return layoutMode is SvgLayoutMode.SchematicMap;
    }

    private static StationRouteAnchorMap ResolveStationRouteAnchors(
        List<MetroStation> stations,
        List<DisplayLineFamily> displayFamilies,
        Dictionary<string, MetroStation> stationsById,
        RenderGeometry geometry,
        SvgRenderOptions options,
        List<string> warnings)
    {
        Dictionary<string, StationRenderAnchor> anchors = [];
        foreach (MetroStation station in stations)
        {
            if (string.IsNullOrWhiteSpace(station.Id) || !geometry.StationPoints.TryGetValue(station.Id!, out SvgPoint rawPoint))
            {
                continue;
            }

            anchors[station.Id!] = new StationRenderAnchor(
                station.Id!,
                rawPoint,
                rawPoint,
                false,
                "raw",
                0,
                [],
                null);
        }

        if (!options.EnableStationRouteAnchoring
            || options.LayoutMode != SvgLayoutMode.Geographic
            || !options.UsePathPoints
            || geometry.Projector is null
            || anchors.Count == 0)
        {
            return CreateStationRouteAnchorMap(anchors);
        }

        Dictionary<string, List<DisplayLineFamily>> familiesByStationId = BuildStationFamilies(stations, displayFamilies);
        Dictionary<string, RoutePointSet> routePointsByFamilyKey = [];

        foreach (MetroStation station in stations)
        {
            if (string.IsNullOrWhiteSpace(station.Id)
                || !anchors.TryGetValue(station.Id!, out StationRenderAnchor rawAnchor)
                || !familiesByStationId.TryGetValue(station.Id!, out List<DisplayLineFamily>? relatedFamilies)
                || relatedFamilies.Count == 0)
            {
                continue;
            }

            List<StationRouteAnchorCandidate> candidates = [];
            foreach (DisplayLineFamily family in relatedFamilies)
            {
                if (!routePointsByFamilyKey.TryGetValue(family.FamilyKey, out RoutePointSet routePointSet))
                {
                    routePointSet = CreateRoutePoints(family, family.PrimaryLine, stationsById, geometry, options, warnings);
                    routePointsByFamilyKey[family.FamilyKey] = routePointSet;
                }

                if (routePointSet.Source != "pathPoints")
                {
                    continue;
                }

                if (TryFindNearestPointOnPolylines(rawAnchor.RawPoint, routePointSet.Polylines, out SvgPoint anchorPoint, out double distance))
                {
                    candidates.Add(new StationRouteAnchorCandidate(family.FamilyKey, anchorPoint, distance));
                }
            }

            anchors[station.Id!] = ResolveStationAnchor(rawAnchor, candidates, options);
        }

        return CreateStationRouteAnchorMap(anchors);
    }

    private static Dictionary<string, List<DisplayLineFamily>> BuildStationFamilies(List<MetroStation> stations, List<DisplayLineFamily> displayFamilies)
    {
        Dictionary<string, List<DisplayLineFamily>> familiesByStationId = [];
        Dictionary<string, List<DisplayLineFamily>> familiesByLineId = [];
        foreach (DisplayLineFamily family in displayFamilies)
        {
            foreach (DisplayServiceVariant variant in family.Variants)
            {
                if (!string.IsNullOrWhiteSpace(variant.LineId))
                {
                    AddFamily(familiesByLineId, variant.LineId, family);
                }

                foreach (string stationId in variant.Stops)
                {
                    AddFamily(familiesByStationId, stationId, family);
                }
            }
        }

        foreach (MetroStation station in stations)
        {
            if (string.IsNullOrWhiteSpace(station.Id))
            {
                continue;
            }

            foreach (string lineId in station.Lines ?? [])
            {
                if (familiesByLineId.TryGetValue(lineId, out List<DisplayLineFamily>? lineFamilies))
                {
                    foreach (DisplayLineFamily family in lineFamilies)
                    {
                        AddFamily(familiesByStationId, station.Id!, family);
                    }
                }
            }
        }

        return familiesByStationId;
    }

    private static void AddFamily(Dictionary<string, List<DisplayLineFamily>> lookup, string key, DisplayLineFamily family)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        if (!lookup.TryGetValue(key, out List<DisplayLineFamily>? families))
        {
            families = [];
            lookup[key] = families;
        }

        if (!families.Any(existing => string.Equals(existing.FamilyKey, family.FamilyKey, StringComparison.Ordinal)))
        {
            families.Add(family);
        }
    }

    private static StationRenderAnchor ResolveStationAnchor(
        StationRenderAnchor rawAnchor,
        List<StationRouteAnchorCandidate> candidates,
        SvgRenderOptions options)
    {
        if (candidates.Count == 0)
        {
            return rawAnchor with { FallbackReason = "no-related-pathPoints-route" };
        }

        double maxDistance = Math.Max(0, options.StationRouteAnchorMaxDistance);
        List<StationRouteAnchorCandidate> tooFar = candidates
            .Where(candidate => candidate.Distance > maxDistance)
            .ToList();
        if (tooFar.Count > 0)
        {
            return rawAnchor with
            {
                FamilyKeys = candidates.Select(candidate => candidate.FamilyKey).ToList(),
                FallbackReason = "too-far",
                Distance = candidates.Min(candidate => candidate.Distance)
            };
        }

        if (candidates.Count == 1)
        {
            StationRouteAnchorCandidate candidate = candidates[0];
            return rawAnchor with
            {
                Point = candidate.Point,
                Applied = true,
                Source = "route-projection",
                Distance = candidate.Distance,
                FamilyKeys = [candidate.FamilyKey],
                FallbackReason = null
            };
        }

        double spread = MeasureAnchorSpread(candidates.Select(candidate => candidate.Point).ToList());
        if (spread > Math.Max(0, options.StationRouteAnchorMultiFamilyMaxSpread))
        {
            return rawAnchor with
            {
                FamilyKeys = candidates.Select(candidate => candidate.FamilyKey).ToList(),
                FallbackReason = "multi-family-anchor-spread-too-large",
                Distance = candidates.Min(candidate => candidate.Distance)
            };
        }

        SvgPoint average = new(
            candidates.Average(candidate => candidate.Point.X),
            candidates.Average(candidate => candidate.Point.Y));
        return rawAnchor with
        {
            Point = average,
            Applied = true,
            Source = "multi-family-route-projection",
            Distance = Distance(rawAnchor.RawPoint, average),
            FamilyKeys = candidates.Select(candidate => candidate.FamilyKey).ToList(),
            FallbackReason = null
        };
    }

    private static double MeasureAnchorSpread(List<SvgPoint> points)
    {
        double spread = 0;
        for (int i = 0; i < points.Count; i++)
        {
            for (int j = i + 1; j < points.Count; j++)
            {
                spread = Math.Max(spread, Distance(points[i], points[j]));
            }
        }

        return spread;
    }

    private static bool TryFindNearestPointOnPolylines(
        SvgPoint rawPoint,
        List<RoutePolyline> polylines,
        out SvgPoint nearestPoint,
        out double nearestDistance)
    {
        nearestPoint = rawPoint;
        nearestDistance = double.MaxValue;
        bool found = false;

        foreach (RoutePolyline polyline in polylines)
        {
            List<SvgPoint> points = polyline.Points;
            for (int i = 1; i < points.Count; i++)
            {
                SvgPoint candidate = ProjectPointToSegment(rawPoint, points[i - 1], points[i]);
                double distance = Distance(rawPoint, candidate);
                if (distance < nearestDistance)
                {
                    nearestPoint = candidate;
                    nearestDistance = distance;
                    found = true;
                }
            }
        }

        return found;
    }

    private static SvgPoint ProjectPointToSegment(SvgPoint point, SvgPoint start, SvgPoint end)
    {
        double dx = end.X - start.X;
        double dy = end.Y - start.Y;
        double lengthSquared = dx * dx + dy * dy;
        if (lengthSquared <= 0.000001)
        {
            return start;
        }

        double t = ((point.X - start.X) * dx + (point.Y - start.Y) * dy) / lengthSquared;
        t = Math.Clamp(t, 0, 1);
        return new SvgPoint(start.X + dx * t, start.Y + dy * t);
    }

    private static StationRouteAnchorMap CreateStationRouteAnchorMap(Dictionary<string, StationRenderAnchor> anchors)
    {
        return new StationRouteAnchorMap(
            anchors.ToDictionary(pair => pair.Key, pair => pair.Value.Point, StringComparer.Ordinal),
            anchors);
    }

    private static SvgPoint GetSchematicSeparationDirection(SvgPoint first, SvgPoint second, string firstId, string secondId)
    {
        double dx = second.X - first.X;
        double dy = second.Y - first.Y;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        if (distance > 0.001)
        {
            return new SvgPoint(dx / distance, dy / distance);
        }

        // Coincident stations have no vector to separate along, so the octant is
        // picked from the id pair instead. string.GetHashCode is seeded per
        // process, which made this pick — and the layout downstream of it — differ
        // between runs, so hash the ids ourselves.
        uint octant = GetStableOrdinalHash(firstId + "|" + secondId) % 8;
        double angle = octant * Math.PI / 4.0;
        return new SvgPoint(Math.Cos(angle), Math.Sin(angle));
    }

    // FNV-1a over the UTF-16 code units. Unlike string.GetHashCode this depends
    // only on the characters, so it is stable across processes and machines.
    private static uint GetStableOrdinalHash(string value)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (char character in value)
            {
                hash ^= character;
                hash *= 16777619;
            }

            return hash;
        }
    }

    private static double GetSchematicStationAnchorWeight(string stationId, Dictionary<string, int> degreeByStation, HashSet<string> interchangeStationIds)
    {
        degreeByStation.TryGetValue(stationId, out int degree);
        double weight = 1 + degree * 0.85;
        if (interchangeStationIds.Contains(stationId) || degree >= 3)
        {
            weight += 2.5;
        }

        return weight;
    }

    private static SvgPoint ClampSchematicStationMovement(
        SvgPoint point,
        SvgPoint original,
        SvgRect bounds,
        double gridSize,
        string stationId,
        Dictionary<string, int> degreeByStation,
        HashSet<string> interchangeStationIds)
    {
        degreeByStation.TryGetValue(stationId, out int degree);
        double maxMovement = (interchangeStationIds.Contains(stationId) || degree >= 3)
            ? gridSize * 0.75
            : gridSize * 1.5;
        double distance = Distance(original, point);
        SvgPoint clamped = point;
        if (distance > maxMovement && distance > 0.001)
        {
            double ratio = maxMovement / distance;
            clamped = new SvgPoint(
                original.X + (point.X - original.X) * ratio,
                original.Y + (point.Y - original.Y) * ratio);
        }

        return new SvgPoint(
            Math.Clamp(clamped.X, bounds.Left, bounds.Right),
            Math.Clamp(clamped.Y, bounds.Top, bounds.Bottom));
    }

    private static int CountSchematicSpacingConflicts(Dictionary<string, SvgPoint> stationPoints, double minimumSpacing)
    {
        List<string> stationIds = stationPoints.Keys.OrderBy(id => id, StringComparer.Ordinal).ToList();
        int conflicts = 0;
        for (int i = 0; i < stationIds.Count; i++)
        {
            for (int j = i + 1; j < stationIds.Count; j++)
            {
                double distance = Distance(stationPoints[stationIds[i]], stationPoints[stationIds[j]]);
                if (distance < minimumSpacing)
                {
                    conflicts++;
                }
            }
        }

        return conflicts;
    }

    private static List<SourceStationPoint> ExpandCenter(List<SourceStationPoint> sourcePoints, double strength)
    {
        strength = Math.Clamp(strength, 0, 0.45);
        if (strength <= 0 || sourcePoints.Count < 3)
        {
            return sourcePoints;
        }

        double minX = sourcePoints.Min(point => point.X);
        double maxX = sourcePoints.Max(point => point.X);
        double minZ = sourcePoints.Min(point => point.Z);
        double maxZ = sourcePoints.Max(point => point.Z);
        double centerX = (minX + maxX) / 2;
        double centerZ = (minZ + maxZ) / 2;
        double halfWidth = Math.Max((maxX - minX) / 2, 1);
        double halfHeight = Math.Max((maxZ - minZ) / 2, 1);

        return sourcePoints
            .Select(point =>
            {
                double normalizedX = (point.X - centerX) / halfWidth;
                double normalizedZ = (point.Z - centerZ) / halfHeight;
                double normalizedDistance = Math.Sqrt(normalizedX * normalizedX + normalizedZ * normalizedZ);
                double centerWeight = Math.Max(0, 1 - Math.Min(1, normalizedDistance));
                double factor = 1 + strength * centerWeight;
                return new SourceStationPoint(
                    point.Id,
                    centerX + (point.X - centerX) * factor,
                    centerZ + (point.Z - centerZ) * factor);
            })
            .ToList();
    }

}
