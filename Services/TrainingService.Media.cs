using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

public partial class TrainingService
{
    public async Task<object> UploadMedia(ClaimsPrincipal user,IFormFile? file,TrainingMediaStorage storage)
    {
        var actor=await ResolveActor(user,"Admin");
        Check(file!=null && file.Length>0,"Chọn ảnh hoặc video để tải lên.");
        var video=file!.ContentType=="video/mp4";
        var limit=video?_limits.MaxVideoBytes:_limits.MaxImageBytes;
        Check(file.Length<=limit,"File vượt dung lượng cho phép.",413);
        await using var memory=new MemoryStream(); await file.CopyToAsync(memory);
        Check(memory.Length<=limit,"File vượt dung lượng cho phép.",413);
        var bytes=memory.ToArray();
        string type,extension;
        if(video)
        {
            Check(IsMp4(bytes),"File không phải video MP4 hợp lệ.",415);
            type="video/mp4";extension=".mp4";
        }
        else
        {
            using var data=SKData.CreateCopy(bytes);using var codec=SKCodec.Create(data);
            Check(codec!=null,"File không phải ảnh hợp lệ.",415);
            var format=codec!.EncodedFormat;
            var imageType=format switch { SKEncodedImageFormat.Jpeg=>"image/jpeg",SKEncodedImageFormat.Png=>"image/png",SKEncodedImageFormat.Webp=>"image/webp",_=>null };
            Check(imageType!=null && file.ContentType==imageType,"Chỉ nhận ảnh JPEG, PNG, WebP hoặc video MP4.",415);
            Check(codec.Info.Width>0 && codec.Info.Height>0 && (long)codec.Info.Width*codec.Info.Height<=_limits.MaxImagePixels,"Kích thước ảnh vượt giới hạn.",413);
            using var bitmap=new SKBitmap(codec.Info);
            Check(codec.GetPixels(bitmap.Info,bitmap.GetPixels())==SKCodecResult.Success,"Ảnh bị hỏng hoặc thiếu dữ liệu.",415);
            type=imageType!;extension=format==SKEncodedImageFormat.Jpeg?".jpg":format==SKEncodedImageFormat.Png?".png":".webp";
        }
        var key=Guid.NewGuid().ToString("N")+extension;
        await using var tx=await BeginMutation();
        // Resolve current identity again inside the write transaction.
        actor=await ResolveActor(user,"Admin");
        await storage.Write(key,bytes);
        var asset=new TrainingMediaAsset { StorageKey=key,ContentType=type!,ByteLength=bytes.Length,UploadedByUserId=actor.UserId,CreatedAt=DateTime.UtcNow };
        _db.TrainingMediaAssets.Add(asset);await _db.SaveChangesAsync();await tx.CommitAsync();
        return new { AssetId=asset.Id,asset.ContentType,asset.ByteLength };
    }
    internal static bool IsMp4(byte[] bytes)
    {
        var offset=0;var ftyp=false;var moov=false;var mdat=false;
        while(offset<bytes.Length)
        {
            if(bytes.Length-offset<8)return false;
            ulong size=System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset,4));
            var kind=System.Text.Encoding.ASCII.GetString(bytes,offset+4,4);var header=8;
            if(size==1)
            {
                if(bytes.Length-offset<16)return false;
                size=System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(bytes.AsSpan(offset+8,8));header=16;
            }
            if(size==0)size=(ulong)(bytes.Length-offset);
            if(size<(ulong)header || size>(ulong)(bytes.Length-offset))return false;
            if(offset==0 && kind!="ftyp")return false;
            if(kind=="ftyp")ftyp=size>=(ulong)(header+8);
            if(kind=="moov")moov=size>(ulong)header;
            if(kind=="mdat")mdat=size>(ulong)header;
            offset+=(int)size;
        }
        return ftyp && moov && mdat;
    }
    public async Task<TrainingMediaAsset> ReadMedia(ClaimsPrincipal user,int id)
    {
        var actor=await ResolveActor(user,"Any");
        var asset=await _db.TrainingMediaAssets.AsNoTracking().SingleOrDefaultAsync(a=>a.Id==id);
        if(asset==null)throw Error(404,"Không tìm thấy file.");
        if(actor.Role!="Admin")
        {
            Check(actor.EmployeeId.HasValue && actor.Role is "Employee" or "Manager","Không có quyền xem ảnh.",403);
            Check(await _db.TrainingContentBlocks.AnyAsync(b=>b.MediaAssetId==id && _db.TrainingCourseAssignments.Any(a=>a.RevisionId==b.RevisionId && a.EmployeeId==actor.EmployeeId)),"File không thuộc chương trình được giao.",403);
        }
        return asset;
    }
}
