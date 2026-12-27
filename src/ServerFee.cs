using System;
using System.Globalization;
using System.Text.RegularExpressions;

// Interpret only explicit amounts and billing periods. Keep the original fields intact.
internal sealed class ServerFee {
    internal string Code,Reason;
    internal decimal Amount;
    internal int Months;
    internal decimal Monthly {get{return Months==0?0:Amount/Months;}}
    internal decimal Annual {get{return Months==0?0:Amount*12/Months;}}
    static readonly Regex Money=new Regex(
        @"\A(?:(?<unit>[A-Z]+|人民币|美元|美金|港元|港币|欧元|英镑|日元|新加坡元|元|€|£|US\$|HK\$)\s*)?"+
        @"(?<value>(?:[0-9]{1,3}(?:,[0-9]{3})+|[0-9]+)(?:\.[0-9]{1,4})?)"+
        @"(?:\s*(?<unit>[A-Z]+|人民币|美元|美金|港元|港币|欧元|英镑|日元|新加坡元|元|€|£|US\$|HK\$))?\z");
    internal static string Display(decimal value){
        return Math.Round(value,2,MidpointRounding.AwayFromZero).ToString("N2",CultureInfo.InvariantCulture);
    }
    static string Currency(string unit){
        switch(unit){
            case "元":case "人民币":case "RMB":return "CNY";
            case "美元":case "美金":case "US$":return "USD";
            case "港元":case "港币":case "HK$":return "HKD";
            case "€":case "欧元":return "EUR";
            case "£":case "英镑":return "GBP";
            case "日元":return "JPY";
            case "新加坡元":return "SGD";
            case "CNY":case "USD":case "HKD":case "EUR":case "GBP":case "SGD":case "JPY":
            case "TWD":case "AUD":case "CAD":case "KRW":case "CHF":case "NZD":case "INR":return unit;
            default:return null;
        }
    }
    static int Period(string input){
        var period=(input??"").Trim().ToLowerInvariant();
        switch(period){
            case "月":case "每月":case "按月":case "月付":case "包月":case "monthly":return 1;
            case "季":case "季度":case "每季度":case "按季":case "季付":case "季度付":case "quarterly":return 3;
            case "半年":case "半年付":case "每半年":case "半年度":return 6;
            case "年":case "每年":case "按年":case "年付":case "包年":case "一年":case "yearly":case "annual":return 12;
            case "两年":case "两年付":case "二年付":return 24;
            case "三年":case "三年付":return 36;
        }
        var match=Regex.Match(period,@"\A([1-9][0-9]?)\s*(个月|月|年)(?:付)?\z");
        return match.Success?int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture)*(match.Groups[2].Value=="年"?12:1):0;
    }
    internal static ServerFee Parse(string price,string cycle){
        var fee=new ServerFee();
        var text=(price??"").Trim().ToUpperInvariant();
        if(text.Length==0){fee.Reason="待填写金额和币种";return fee;}
        var match=text.Length<=48?Money.Match(text):Match.Empty;
        if(!match.Success||match.Groups["unit"].Captures.Count!=1||
            (fee.Code=Currency(match.Groups["unit"].Value))==null||
            !decimal.TryParse(match.Groups["value"].Value,NumberStyles.AllowDecimalPoint|NumberStyles.AllowThousands,
                CultureInfo.InvariantCulture,out fee.Amount)||fee.Amount>999999999999m){
            fee.Reason="请明确金额和币种，如 120 元或 USD 15";return fee;
        }
        fee.Months=Period(cycle);
        if(fee.Months==0)fee.Reason="请填写明确的月数或年数";
        return fee;
    }
    internal static ServerFee For(Entry server){
        if(!server.Server||server.Archived)return new ServerFee{Reason="不在统计范围"};
        if(server.Days<0)return new ServerFee{Reason="已过期"};
        if(server.Auto=="不续费")return new ServerFee{Reason="已标记不续费"};
        return Parse(server.Price,server.Cycle);
    }
}
