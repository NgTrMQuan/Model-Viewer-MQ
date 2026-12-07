' ============================================================================
'  MK Model Viewer - Xuất mô hình + iProperties cho chế độ ngoại tuyến
'  Chạy trong Inventor: Manage > iLogic > iLogic Browser > External Rules
'  (hoặc tạo Rule mới, dán toàn bộ code này vào) rồi bấm Run.
'  Kết quả: <TênFile>.obj và <TênFile>.json đặt cạnh file .iam/.ipt.
'  Đơn vị xuất: mm.
' ============================================================================
Imports System.IO
Imports System.Text
Imports System.Globalization

Sub Main()
	Dim doc As Document = ThisApplication.ActiveDocument
	If doc Is Nothing OrElse (doc.DocumentType <> DocumentTypeEnum.kAssemblyDocumentObject _
		AndAlso doc.DocumentType <> DocumentTypeEnum.kPartDocumentObject) Then
		MessageBox.Show("Hãy mở một file .iam hoặc .ipt rồi chạy lại.", "MK Model Viewer")
		Exit Sub
	End If
	If doc.FullFileName = "" Then
		MessageBox.Show("Hãy lưu file trước khi xuất.", "MK Model Viewer") : Exit Sub
	End If

	' Độ mịn lưới (cm, đơn vị nội bộ Inventor). Nhỏ hơn = mịn hơn, file nặng hơn.
	Dim tol As Double = 0.01

	Dim baseName As String = Path.Combine(Path.GetDirectoryName(doc.FullFileName), Path.GetFileNameWithoutExtension(doc.FullFileName))
	Dim obj As New StringBuilder()
	Dim parts As New Dictionary(Of String, Document)()
	Dim vOffset As Integer = 0
	Dim ci As CultureInfo = CultureInfo.InvariantCulture
	obj.AppendLine("# MK Model Viewer export - don vi mm")

	If doc.DocumentType = DocumentTypeEnum.kAssemblyDocumentObject Then
		Dim asm As AssemblyDocument = doc
		Dim leafs As ComponentOccurrencesEnumerator = asm.ComponentDefinition.Occurrences.AllLeafOccurrences
		Dim count As New Dictionary(Of String, Integer)()
		For Each occ As ComponentOccurrence In leafs
			If occ.Suppressed OrElse Not occ.Visible Then Continue For
			Dim pdoc As Document = occ.Definition.Document
			Dim code As String = PartNo(pdoc)
			If Not parts.ContainsKey(code) Then parts.Add(code, pdoc)
			If Not count.ContainsKey(code) Then count(code) = 0
			count(code) += 1
			If Not TypeOf occ.Definition Is PartComponentDefinition Then Continue For
			Dim pdef As PartComponentDefinition = occ.Definition
			For Each body As SurfaceBody In pdef.SurfaceBodies
				vOffset = WriteBody(obj, body, code & ":" & count(code), tol, vOffset, ci, occ.Transformation)
			Next
		Next
	Else
		Dim prt As PartDocument = doc
		Dim code As String = PartNo(prt)
		parts.Add(code, prt)
		Dim i As Integer = 0
		For Each body As SurfaceBody In prt.ComponentDefinition.SurfaceBodies
			If Not body.Visible Then Continue For
			i += 1
			vOffset = WriteBody(obj, body, code & ":" & i, tol, vOffset, ci)
		Next
	End If

	Dim enc As New UTF8Encoding(False)
	File.WriteAllText(baseName & ".obj", obj.ToString(), enc)
	File.WriteAllText(baseName & ".json", BuildJson(doc, parts, ci), enc)

	MessageBox.Show("Đã xuất " & parts.Count & " chi tiết:" & vbCrLf & baseName & ".obj" & vbCrLf & baseName & ".json" & vbCrLf & vbCrLf & _
		"Kéo cả 2 file vào MK Model Viewer (chế độ ngoại tuyến).", "MK Model Viewer")
End Sub

' ---------- Ghi lưới tam giác của một khối vào OBJ ----------
Function WriteBody(sb As StringBuilder, body As SurfaceBody, name As String, tol As Double, vOffset As Integer, ci As CultureInfo, Optional m As Matrix = Nothing) As Integer
	Dim vc As Integer, fc As Integer
	Dim coords() As Double = {}, norms() As Double = {}
	Dim idx() As Integer = {}
	Try
		body.CalculateFacets(tol, vc, fc, coords, norms, idx)
	Catch
		Return vOffset
	End Try
	If vc = 0 Then Return vOffset
	If m IsNot Nothing Then
		For i As Integer = 0 To vc - 1
			Dim x As Double = coords(i * 3), y As Double = coords(i * 3 + 1), z As Double = coords(i * 3 + 2)
			coords(i * 3) = m.Cell(1, 1) * x + m.Cell(1, 2) * y + m.Cell(1, 3) * z + m.Cell(1, 4)
			coords(i * 3 + 1) = m.Cell(2, 1) * x + m.Cell(2, 2) * y + m.Cell(2, 3) * z + m.Cell(2, 4)
			coords(i * 3 + 2) = m.Cell(3, 1) * x + m.Cell(3, 2) * y + m.Cell(3, 3) * z + m.Cell(3, 4)
		Next
	End If
	sb.AppendLine("o " & name.Replace(" ", "_"))
	For i As Integer = 0 To vc - 1
		' cm -> mm
		sb.AppendLine("v " & (coords(i * 3) * 10).ToString("0.####", ci) & " " & (coords(i * 3 + 1) * 10).ToString("0.####", ci) & " " & (coords(i * 3 + 2) * 10).ToString("0.####", ci))
	Next
	For i As Integer = 0 To fc - 1
		' VertexIndices bắt đầu từ 1
		sb.AppendLine("f " & (idx(i * 3) + vOffset) & " " & (idx(i * 3 + 1) + vOffset) & " " & (idx(i * 3 + 2) + vOffset))
	Next
	Return vOffset + vc
End Function

' ---------- iProperties ----------
Function Prop(d As Document, setName As String, propName As String) As String
	Try
		Dim v As Object = d.PropertySets.Item(setName).Item(propName).Value
		If v Is Nothing Then Return ""
		Return CStr(v).Trim()
	Catch
		Return ""
	End Try
End Function

Function PartNo(d As Document) As String
	Dim p As String = Prop(d, "Design Tracking Properties", "Part Number")
	If p = "" Then p = Path.GetFileNameWithoutExtension(d.FullFileName)
	Return p.Replace(" ", "_")
End Function

Function Mass(d As Document) As String
	Try
		Dim m As Double
		If d.DocumentType = DocumentTypeEnum.kPartDocumentObject Then
			m = CType(d, PartDocument).ComponentDefinition.MassProperties.Mass
		Else
			m = CType(d, AssemblyDocument).ComponentDefinition.MassProperties.Mass
		End If
		Return m.ToString("0.###", CultureInfo.InvariantCulture) & " kg"
	Catch
		Return ""
	End Try
End Function

Function Material(d As Document) As String
	Try
		If d.DocumentType = DocumentTypeEnum.kPartDocumentObject Then
			Return CType(d, PartDocument).ActiveMaterial.DisplayName
		End If
	Catch
	End Try
	Return Prop(d, "Design Tracking Properties", "Material")
End Function

Function J(s As String) As String
	If s Is Nothing Then s = ""
	Return """" & s.Replace("\", "\\").Replace("""", "\""").Replace(vbCr, "").Replace(vbLf, "\n").Replace(vbTab, " ") & """"
End Function

Function BuildJson(root As Document, parts As Dictionary(Of String, Document), ci As CultureInfo) As String
	Dim sb As New StringBuilder()
	sb.Append("{""assembly"":{")
	sb.Append("""code"":" & J(PartNo(root)) & ",""name"":" & J(Prop(root, "Design Tracking Properties", "Description")))
	sb.Append(",""designer"":" & J(Prop(root, "Design Tracking Properties", "Designer")))
	sb.Append(",""date"":" & J(DateTime.Now.ToString("yyyy-MM-dd")) & "},""parts"":[")
	Dim first As Boolean = True
	For Each kv As KeyValuePair(Of String, Document) In parts
		Dim d As Document = kv.Value
		Dim tol As New List(Of String)()
		Dim surf As String = ""
		Try
			For Each p As [Property] In d.PropertySets.Item("Inventor User Defined Properties")
				Dim n As String = p.Name
				Dim v As String = If(p.Value Is Nothing, "", CStr(p.Value))
				Dim ln As String = n.ToLower()
				If ln.Contains("nhám") OrElse ln.Contains("nham") OrElse ln.Contains("roughness") Then
					surf = v
				ElseIf ln.Contains("dung sai") OrElse ln.Contains("tolerance") OrElse ln.Contains("lắp ghép") OrElse ln.Contains("lap ghep") OrElse ln.Contains("gd&t") Then
					tol.Add("[" & J(n) & "," & J(v) & "," & J("") & "]")
				End If
			Next
		Catch
		End Try
		Dim nm As String = Prop(d, "Design Tracking Properties", "Description")
		If nm = "" Then nm = Prop(d, "Summary Information", "Title")
		If nm = "" Then nm = Path.GetFileNameWithoutExtension(d.FullFileName)
		If Not first Then sb.Append(",")
		first = False
		sb.Append("{""code"":" & J(kv.Key))
		sb.Append(",""name"":" & J(nm))
		sb.Append(",""material"":" & J(Material(d)))
		sb.Append(",""mass"":" & J(Mass(d)))
		sb.Append(",""designer"":" & J(Prop(d, "Design Tracking Properties", "Designer")))
		sb.Append(",""checker"":" & J(Prop(d, "Design Tracking Properties", "Checked By")))
		sb.Append(",""rev"":" & J(Prop(d, "Summary Information", "Revision Number")))
		sb.Append(",""surf"":" & J(surf))
		sb.Append(",""note"":" & J(Prop(d, "Summary Information", "Comments")))
		sb.Append(",""file"":" & J(Path.GetFileName(d.FullFileName)))
		sb.Append(",""tol"":[" & String.Join(",", tol) & "]}")
	Next
	sb.Append("]}")
	Return sb.ToString()
End Function
