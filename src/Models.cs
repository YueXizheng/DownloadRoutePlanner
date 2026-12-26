using System;
using System.Collections.Generic;

namespace DownloadRoutePlanner
{
    public class RuleDefinition
    {
        public string id { get; set; }
        public string name { get; set; }
        public string targetTemplate { get; set; }
        public string why { get; set; }
        public List<string> nextSteps { get; set; }
        public List<string> categories { get; set; }

        public RuleDefinition()
        {
            id = "";
            name = "";
            targetTemplate = "";
            why = "";
            nextSteps = new List<string>();
            categories = null;
        }

        public RuleDefinition Clone()
        {
            RuleDefinition copy = new RuleDefinition();
            copy.id = id;
            copy.name = name;
            copy.targetTemplate = targetTemplate;
            copy.why = why;
            copy.nextSteps = nextSteps == null ? new List<string>() : new List<string>(nextSteps);
            copy.categories = categories == null ? null : new List<string>(categories);
            return copy;
        }
    }

    public class LocationDefinition
    {
        public string id { get; set; }
        public string name { get; set; }
        public string path { get; set; }
        public string why { get; set; }

        public LocationDefinition()
        {
            id = "";
            name = "";
            path = "";
            why = "";
        }

        public LocationDefinition Clone()
        {
            LocationDefinition copy = new LocationDefinition();
            copy.id = id;
            copy.name = name;
            copy.path = path;
            copy.why = why;
            return copy;
        }
    }

    public class AppDefinition
    {
        public string id { get; set; }
        public string name { get; set; }
        public string ruleId { get; set; }
        public string downloadId { get; set; }
        public Dictionary<string, string> parameters { get; set; }
        public string extraWhy { get; set; }
        public List<string> extraNext { get; set; }

        public AppDefinition()
        {
            id = "";
            name = "";
            ruleId = "";
            downloadId = "";
            parameters = new Dictionary<string, string>();
            extraWhy = "";
            extraNext = new List<string>();
        }

        public AppDefinition Clone()
        {
            AppDefinition copy = new AppDefinition();
            copy.id = id;
            copy.name = name;
            copy.ruleId = ruleId;
            copy.downloadId = downloadId;
            copy.parameters = parameters == null
                ? new Dictionary<string, string>()
                : new Dictionary<string, string>(parameters, StringComparer.Ordinal);
            copy.extraWhy = extraWhy;
            copy.extraNext = extraNext == null ? new List<string>() : new List<string>(extraNext);
            return copy;
        }
    }

    public class Roadmap
    {
        public int version { get; set; }
        public string updatedAt { get; set; }
        public string source { get; set; }
        public List<RuleDefinition> rules { get; set; }
        public List<LocationDefinition> locations { get; set; }
        public List<AppDefinition> apps { get; set; }

        public Roadmap()
        {
            version = 1;
            updatedAt = "";
            source = "";
            rules = new List<RuleDefinition>();
            locations = new List<LocationDefinition>();
            apps = new List<AppDefinition>();
        }
    }

    public class CompiledRoute
    {
        public RuleDefinition Rule;
        public LocationDefinition Location;
        public string TargetRaw;
        public string Target;
        public bool TargetDateResolved;
        public string LocationRaw;
        public string LocationPath;
        public bool LocationDateResolved;
        public string ResolvedMonth;
        public List<string> MissingParams;
        public bool CanCopyTarget;
        public bool CanCopyLocation;
        public string Why;
        public List<string> NextSteps;

        public CompiledRoute()
        {
            TargetRaw = "";
            Target = "";
            LocationRaw = "";
            LocationPath = "";
            ResolvedMonth = "";
            MissingParams = new List<string>();
            Why = "";
            NextSteps = new List<string>();
        }
    }

    public enum RecordKind
    {
        App,
        Location,
        Rule
    }
}
