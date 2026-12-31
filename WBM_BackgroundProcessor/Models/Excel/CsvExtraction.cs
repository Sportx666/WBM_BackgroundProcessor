using Microsoft.VisualBasic.FileIO;
using OfficeOpenXml;
using System.Configuration;
using System.Data;
using System.Text;
using static WBM_BackgroundProcessor.Models.Excel.ExcelExtraction;

namespace WBM_BackgroundProcessor.Models.Excel
{
    public class CsvExtraction
    {
        public static List<List<string>> ReadDataFromCSV()
        {
            List<List<string>> csvData = new List<List<string>>();

            // parse cvs file
            using (TextFieldParser csvReader = new TextFieldParser(ConfigurationManager.AppSettings["CSVFileName"]))
            {
                csvReader.SetDelimiters(new string[] { "," });
                csvReader.HasFieldsEnclosedInQuotes = true;
                string[] colFields = csvReader.ReadFields();
                colFields = csvReader.ReadFields();
                colFields = csvReader.ReadFields();// skip two

                while (!csvReader.EndOfData)
                {
                    List<string> fieldData = csvReader.ReadFields().ToList();
                    //while (fieldData[8] == null || fieldData[8] == "")
                    //{
                    //    if (csvReader.EndOfData)
                    //        break;
                    //    fieldData = csvReader.ReadFields().ToList();
                    //}
                    for (int i = 0; i < fieldData.Count; i++)
                    {
                        if (fieldData[i] == "")
                        {
                            fieldData[i] = null;
                        }
                    }
                    fieldData.Add(null);

                    // for if I'm summing the same charges
                    /*if (csvData.Count() > 0 && csvData[csvData.Count - 1][8] == fieldData[8] && csvData[csvData.Count - 1][2] == fieldData[2])
                    {
                        csvData[csvData.Count - 1][5] = (decimal.Parse(csvData[csvData.Count - 1][5]) + decimal.Parse(fieldData[5])).ToString();
                        csvData[csvData.Count - 1][6] = (int.Parse(csvData[csvData.Count - 1][6]) + int.Parse(fieldData[6])).ToString();
                        csvData[csvData.Count - 1][7] = (decimal.Parse(csvData[csvData.Count - 1][7]) + decimal.Parse(fieldData[7])).ToString();
                    }
                    else*/
                        csvData.Add(fieldData);
                }
            }
            return csvData;
        }
        public class DataClass
        {
            public string Action { get; set; }
            public string TC { get; set; }
            public string DESCRIPTION { get; set; }
            public string Category { get; set; }
        }

        public static Dictionary<string, List<DataClass>> Extract()
        {
            Dictionary<string, List<DataClass>> ExcelValues = new Dictionary<string, List<DataClass>>();
            try
            {
                MemoryStream ms = new MemoryStream();
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                ExcelPackage epmap = new ExcelPackage(new System.IO.FileInfo(ConfigurationManager.AppSettings["Classification"]));
                ExcelWorksheets wss = epmap.Workbook.Worksheets;
                ExcelWorksheet ws = wss.Where(x => x.Name == "Sheet1").First();
                int rwcnt = 2;
                while (ws.Cells[rwcnt, 1].Value != null)
                {
                    DataClass curRow = new DataClass();
                    curRow.Action = ws.Cells[rwcnt, 1].Value.ToString();
                    curRow.TC = ws.Cells[rwcnt, 2].Value.ToString();
                    curRow.DESCRIPTION = ws.Cells[rwcnt, 3].Value.ToString();
                    curRow.Category = ws.Cells[rwcnt, 4].Value.ToString();
                    if (ExcelValues.TryGetValue(curRow.Action, out List<DataClass> listDC))
                        listDC.Add(curRow);
                    else
                        ExcelValues.Add(curRow.Action, new List<DataClass> { curRow });
                    rwcnt++;
                }
            }
            catch (Exception ex)
            {
            }
            return ExcelValues;
        }
    }
}
